import json
import os
import platform
import shutil
import socket
from collections import Counter, deque
from datetime import datetime, timezone
from http.client import HTTPConnection
from pathlib import Path
from threading import Lock
from time import monotonic, perf_counter, time

IMDS_HOST = "169.254.169.254"
IMDS_PATH = "/metadata/instance/compute?api-version=2021-02-01&format=json"
IMDS_FIELDS = ("name", "location", "vmSize", "resourceGroupName", "osType", "zone",
               "offer", "sku", "priority")
STARTED_AT = monotonic()
STANDARD_METHODS = {"GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "OPTIONS", "TRACE", "CONNECT"}


def timestamp(seconds):
    return datetime.fromtimestamp(seconds, timezone.utc).isoformat()


class RequestMetrics:
    def __init__(self):
        self.lock = Lock()
        self.total = 0
        self.duration_ms = 0
        self.statuses = Counter()
        self.routes = Counter()
        self.minutes = Counter()
        self.recent = deque(maxlen=25)

    def record(self, scope, status, elapsed_ms):
        # A matched route supplies the template. Unmatched paths share one fixed label.
        route = getattr(scope.get("route"), "path", None) or "(không khớp)"
        method = scope["method"] if scope["method"] in STANDARD_METHODS else "OTHER"
        now = time()
        minute = int(now // 60)
        with self.lock:
            self.total += 1
            self.duration_ms += elapsed_ms
            self.statuses[f"{status // 100}xx"] += 1
            self.routes[route] += 1
            self.minutes[minute] += 1
            for old in list(self.minutes):
                if old < minute - 29 or old > minute:
                    del self.minutes[old]

            if route not in {"/health", "/dashboard", "/admin"} and not route.startswith("/admin/"):
                self.recent.appendleft({
                    "time": timestamp(now), "method": method, "route": route,
                    "status": status, "ms": round(elapsed_ms, 2),
                })

    def snapshot(self):
        minute = int(time() // 60)
        with self.lock:
            return {
                "total": self.total,
                "status": {key: self.statuses[key] for key in ("2xx", "4xx", "5xx")},
                "average_ms": round(self.duration_ms / self.total, 2) if self.total else None,
                "top_routes": [{"route": route, "count": count}
                               for route, count in self.routes.most_common(8)],
                "per_minute": [{"time": timestamp(bucket * 60), "count": self.minutes[bucket]}
                               for bucket in range(minute - 29, minute + 1)],
                "recent": list(self.recent),
            }


class RequestMetricsMiddleware:
    def __init__(self, app, metrics):
        self.app = app
        self.metrics = metrics

    async def __call__(self, scope, receive, send):
        if scope["type"] != "http":
            await self.app(scope, receive, send)
            return
        start = perf_counter()
        status = 500

        async def observe(message):
            nonlocal status
            if message["type"] == "http.response.start":
                status = message["status"]
            await send(message)

        try:
            await self.app(scope, receive, observe)
        finally:
            self.metrics.record(scope, status, (perf_counter() - start) * 1000)


class AzureMetadata:
    def __init__(self):
        self.lock = Lock()
        self.expires_at = 0
        self.cached = None

    def get(self):
        if os.getenv("AZURE_IMDS") == "0":
            return {"available": False, "reason": "Đã tắt qua AZURE_IMDS=0."}
        with self.lock:
            if monotonic() >= self.expires_at:
                self.cached = self.fetch()
                self.expires_at = monotonic() + 300
            return self.cached

    @staticmethod
    def fetch():
        # Connect directly to IMDS without a proxy or redirect handling.
        connection = HTTPConnection(IMDS_HOST, timeout=1.5)
        try:
            connection.request("GET", IMDS_PATH, headers={"Metadata": "true"})
            response = connection.getresponse()
            if response.status != 200:
                return {"available": False, "reason": f"Azure IMDS trả HTTP {response.status}."}
            data = json.loads(response.read(65537))
            if not isinstance(data, dict):
                raise ValueError("Invalid compute metadata")
            return {"available": True, **{
                field: data[field] for field in IMDS_FIELDS
                if isinstance(data.get(field), str)
            }}
        except (TimeoutError, OSError):
            return {"available": False, "reason": "Không kết nối được Azure IMDS."}
        except Exception:
            return {"available": False, "reason": "Phản hồi Azure IMDS không đọc được."}
        finally:
            connection.close()


def read_memory():
    values = {"total": None, "available": None, "used": None}
    fields = {"MemTotal": "total", "MemAvailable": "available"}
    try:
        for line in Path("/proc/meminfo").read_text().splitlines():
            name, _, value = line.partition(":")
            if name in fields:
                values[fields[name]] = int(value.split()[0]) * 1024
        if values["total"] is not None and values["available"] is not None:
            values["used"] = values["total"] - values["available"]
    except (OSError, ValueError, IndexError):
        pass
    return values


def read_uptimes():
    try:
        host = float(Path("/proc/uptime").read_text().split()[0])
    except (OSError, ValueError, IndexError):
        return monotonic() - STARTED_AT, None
    try:
        fields = Path("/proc/self/stat").read_text().rsplit(")", 1)[-1].split()
        process_start = int(fields[19]) / os.sysconf("SC_CLK_TCK")
        return max(0, host - process_start), host
    except (OSError, ValueError, IndexError, AttributeError):
        return monotonic() - STARTED_AT, host


def system_snapshot(data_dir, host, metrics, azure):
    try:
        disk = shutil.disk_usage(data_dir)._asdict()
    except OSError:
        disk = {"total": None, "used": None, "free": None}
    try:
        sqlite_bytes = (data_dir / "game.sqlite3").stat().st_size
    except OSError:
        sqlite_bytes = None
    try:
        load = os.getloadavg()
    except (AttributeError, OSError):
        load = None
    api_uptime, host_uptime = read_uptimes()
    return {
        "server_time": timestamp(time()),
        "host": host,
        "hostname": socket.gethostname(),
        "python_version": platform.python_version(),
        "platform": platform.platform(),
        "cpu_count": os.cpu_count(),
        "load_average": load,
        "memory": read_memory(),
        "disk": disk,
        "sqlite_bytes": sqlite_bytes,
        "api_uptime_s": round(api_uptime, 1),
        "host_uptime_s": host_uptime,
        "azure": azure.get(),
        "requests": metrics.snapshot(),
    }
