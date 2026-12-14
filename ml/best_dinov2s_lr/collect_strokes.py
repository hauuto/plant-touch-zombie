"""Collect phone strokes on a trusted LAN and rasterize them like Unity."""
import argparse
from http.server import BaseHTTPRequestHandler, HTTPServer
import ipaddress
import json
import math
from pathlib import Path
import re
import socket
import struct
import subprocess
import threading
import time
import zlib

CIRCLE_TARGETS = {"tron": 40, "tron_open": 40, "9": 20, "hexagon": 15, "sao": 10, "tim": 10,
                  "sam": 10, "tam_giac": 10, "vuong": 10}
TARGETS = {**CIRCLE_TARGETS, "6": 60, "1_flag": 30, "2": 20, "3": 20, "4": 20, "5": 20,
           "I": 20, "gach": 20}
SIZE = 224
MAX_BODY = 512_000
DISK = [(dx, dy) for dx in range(-3, 4) for dy in range(-3, 4) if dx*dx + dy*dy <= 9]

PAGE = """<!doctype html><html lang="vi"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Thu nét ngón tay</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#eeeae0;color:#212b25;font:16px system-ui,sans-serif}
main{max-width:540px;margin:auto;padding:12px 14px 28px}h1{font-size:1.35rem;margin:0}
header{display:flex;align-items:center;justify-content:space-between;gap:8px}
#classes{display:grid;grid-template-columns:repeat(4,1fr);gap:6px;margin:12px 0}
button{min-height:44px;border:1px solid #abae9f;border-radius:9px;background:#fff;color:inherit;font:inherit;padding:7px;cursor:pointer}
button[aria-pressed=true],#save{background:#245b47;color:white;border-color:#245b47}button:disabled{opacity:.55}
small{display:block;font-size:.72rem}canvas{width:100%;aspect-ratio:1;display:block;background:#fff;touch-action:none;
border:1px solid #b4b7a8;border-radius:12px;overscroll-behavior:contain}
#actions{display:grid;grid-template-columns:1fr 1fr 1.25fr;gap:6px;margin-top:8px}
#status{min-height:1.5em;margin:8px 0}#hint{margin:8px 0}body{overscroll-behavior:none}
</style>
<main><header><h1>Thu nét ngón tay</h1><button id="finish">Kết thúc</button></header>
<nav id="classes" aria-label="Lớp ký hiệu"></nav>
<p id="hint"></p>
<canvas id="drawing" aria-label="Ô vẽ"></canvas>
<div id="actions"><button id="clear">Xóa</button><button id="undo">Hoàn tác</button><button id="save">Lưu mẫu</button></div>
<p id="status" role="status" aria-live="polite"></p></main>
<script>
const el=id=>document.getElementById(id), canvas=el('drawing'), ctx=canvas.getContext('2d');
const names={tron:'Tròn',tron_open:'Tròn hở/méo','9':'9',hexagon:'Lục giác',sao:'Sao',tim:'Tim',
  sam:'Sấm',tam_giac:'Tam giác',vuong:'Vuông','6':'6','1_flag':'1 có cờ',
  '2':'2','3':'3','4':'4','5':'5','I':'I · dọc','gach':'Gạch ngang'};
const hints={tron:'Vẽ vòng tròn bình thường, nhanh như lúc chơi.',
  tron_open:'Thử nét hở, chồng đầu cuối, méo trứng hoặc nghiêng. Đổi điểm bắt đầu và chiều vẽ.',
  '9':'Vẽ số 9 để kiểm tra nhận dạng.'};
let state, label='tron', strokes=[], active=null, dims=null, busy=false, done=false;
const status=message=>el('status').textContent=message;
function render(){
  if(!state)return;
  el('classes').replaceChildren(...state.order.map(key=>{
    const b=document.createElement('button'), n=document.createElement('small');
    b.type='button'; b.setAttribute('aria-pressed',key===label); b.textContent=names[key];
    n.textContent=state.counts[key]+'/'+state.targets[key]; b.append(n);
    b.onclick=()=>{if(busy||active!==null||done)return;
      if(key!==label&&strokes.length&&!confirm('Bỏ nét chưa lưu để chuyển lớp?'))return;
      if(key!==label){strokes=[];dims=null;label=key;paint();render();}
    };return b;
  }));
  el('hint').textContent=(hints[label]||'Vẽ '+names[label]+'.')+' Bấm Lưu mẫu sau mỗi hình.';
  el('save').disabled=busy||done||active!==null||!strokes.some(s=>s.length>1);
  el('clear').disabled=el('undo').disabled=busy||done||active!==null||!strokes.length;
  el('finish').disabled=busy||done||active!==null;
}
function paint(){
  ctx.clearRect(0,0,canvas.width,canvas.height); if(!dims)return;
  ctx.save();ctx.scale(canvas.width/dims.width,canvas.height/dims.height);
  ctx.lineWidth=5;ctx.lineCap=ctx.lineJoin='round';ctx.strokeStyle=ctx.fillStyle='#171717';
  for(const s of strokes){
    ctx.beginPath();ctx.arc(s[0].x,s[0].y,2.5,0,2*Math.PI);ctx.fill();
    ctx.beginPath();ctx.moveTo(s[0].x,s[0].y);
    for(const p of s.slice(1))ctx.lineTo(p.x,p.y);
    ctx.stroke();
  }
  ctx.restore();
}
new ResizeObserver(()=>{canvas.width=Math.round(canvas.clientWidth*devicePixelRatio);
  canvas.height=Math.round(canvas.clientHeight*devicePixelRatio);paint();}).observe(canvas);
function point(e){
  const box=canvas.getBoundingClientRect();
  const clip=(fraction)=>Math.min(1,Math.max(0,fraction));
  return {x:clip((e.clientX-box.left)/box.width)*dims.width,
          y:clip((e.clientY-box.top)/box.height)*dims.height,t_ms:Math.round(e.timeStamp)};
}
canvas.onpointerdown=e=>{
  if(!state||busy||done||active!==null||e.button!==0)return;
  e.preventDefault();if(!dims)dims={width:canvas.clientWidth,height:canvas.clientHeight,
                                 device_pixel_ratio:devicePixelRatio};
  active=e.pointerId;canvas.setPointerCapture(active);strokes.push([point(e)]);paint();render();
};
canvas.onpointermove=e=>{
  if(e.pointerId!==active)return;e.preventDefault();
  const samples=e.getCoalescedEvents?.();
  for(const sample of samples?.length?samples:[e])strokes.at(-1).push(point(sample));
  paint();
};
canvas.onpointerup=e=>{
  if(e.pointerId!==active)return;e.preventDefault();strokes.at(-1).push(point(e));
  active=null;paint();render();
};
canvas.onpointercancel=()=>{if(active!==null){strokes.pop();active=null;paint();render();}};
el('clear').onclick=()=>{strokes=[];dims=null;paint();render();status('Đã xóa nét chưa lưu.');};
el('undo').onclick=()=>{strokes.pop();if(!strokes.length)dims=null;paint();render();};
async function post(path,data){
  const res=await fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
  const result=await res.json();if(!res.ok)throw Error(result.error);return result;
}
el('save').onclick=async()=>{
  if(busy)return;busy=true;render();
  try{
    state=await post('/sample',{label,canvas:dims,strokes});
    strokes=[];dims=null;paint();navigator.vibrate?.(45);
    status('Đã lưu mẫu '+state.saved+' · '+names[label]+'.');
  } catch(error){status('Chưa lưu được. '+error.message);}
  finally{busy=false;render();}
};
el('finish').onclick=async()=>{
  if(busy||!confirm(strokes.length?'Bỏ nét chưa lưu và kết thúc?':'Kết thúc và tắt máy chủ thu nét?'))return;
  busy=true;render();
  try{await post('/finish',{});done=true;status('Đã kết thúc. Các mẫu đã lưu trên PC.');}
  catch(error){status(error.message);}finally{busy=false;render();}
};
fetch('/status').then(r=>r.json()).then(r=>{state=r;render();}).catch(()=>status('Không kết nối được với máy chủ.'));
</script></html>"""


def f32(value):
    return struct.unpack("f", struct.pack("f", value))[0]


def png_chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))


def raster_png(strokes, canvas):
    # Unity uses bottom-left screen and texture coordinates. Browser and PNG use top-left.
    ratio = canvas["device_pixel_ratio"]
    points = [[(f32(p["x"] * ratio), f32((canvas["height"] - p["y"]) * ratio)) for p in line]
              for line in strokes]
    filtered = []
    for line in points:
        keep = [line[0]]
        for x, y in line[1:-1]:
            if math.hypot(x - keep[-1][0], y - keep[-1][1]) >= 8:
                keep.append((x, y))
        if math.dist(line[-1], keep[-1]) > .1:
            keep.append(line[-1])
        filtered.append(keep)
    if not any(len(line) > 1 for line in filtered):
        raise ValueError("Hãy vẽ ít nhất một nét có độ dài.")
    xs, ys = zip(*(p for line in filtered for p in line))
    left, bottom = min(xs), min(ys)
    w, h = max(1, f32(max(xs)-left)), max(1, f32(max(ys)-bottom))
    side = f32(max(w, h) * f32(1 + f32(2 * f32(.12))))
    scale = f32((SIZE - 1) / side)
    ox, oy = f32((SIZE-f32(w*scale))/2), f32((SIZE-f32(h*scale))/2)
    pixels = bytearray(b"\xff" * (SIZE * SIZE))
    for line in filtered:
        mapped = [(round(f32(f32(f32(x-left)*scale)+ox)),
                   round(f32(f32(f32(y-bottom)*scale)+oy))) for x, y in line]
        for (ax, ay), (bx, by) in zip(mapped, mapped[1:]):
            steps = max(1, abs(bx-ax), abs(by-ay))
            for step in range(steps + 1):
                t = f32(step / steps)
                cx, cy = round(f32(ax+f32((bx-ax)*t))), round(f32(ay+f32((by-ay)*t)))
                for dx, dy in DISK:
                    px, py = cx + dx, cy + dy
                    if 0 <= px < SIZE and 0 <= py < SIZE:
                        pixels[(SIZE-1-py)*SIZE + px] = 0
    raw = b"".join(b"\0" + pixels[i:i+SIZE] for i in range(0, len(pixels), SIZE))
    head = struct.pack(">IIBBBBB", SIZE, SIZE, 8, 0, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + png_chunk(b"IHDR", head) + png_chunk(b"IDAT", zlib.compress(raw)) + png_chunk(b"IEND", b"")


def validated(body):
    def finite(value, low, high):
        return type(value) in (int, float) and low <= value <= high

    label, canvas, strokes = body["label"], body["canvas"], body["strokes"]
    if label not in TARGETS or not isinstance(strokes, list) or not 1 <= len(strokes) <= 32:
        raise ValueError("Lớp hoặc danh sách nét không hợp lệ.")
    width, height = canvas["width"], canvas["height"]
    ratio = canvas.get("device_pixel_ratio", 1)
    if not finite(width, 1, 8192) or not finite(height, 1, 8192) or not finite(ratio, .25, 10):
        raise ValueError("Kích thước ô vẽ không hợp lệ.")
    clean = []
    total = 0
    for line in strokes:
        if not isinstance(line, list) or not line:
            raise ValueError("Nét trống.")
        total += len(line)
        if total > 8000:
            raise ValueError("Mẫu có quá nhiều điểm.")
        checked = []
        for point in line:
            x, y, t = point["x"], point["y"], point["t_ms"]
            if not finite(x, 0, width) or not finite(y, 0, height) or not finite(t, 0, 1e12):
                raise ValueError("Tọa độ hoặc thời gian không hợp lệ.")
            checked.append(dict(x=x, y=y, t_ms=t))
        clean.append(checked)
    return label, dict(width=width, height=height, device_pixel_ratio=ratio), clean


def lan_addresses():
    if __import__("os").name == "nt":
        result = subprocess.run(["ipconfig"], capture_output=True, errors="replace", check=False)
        for block in re.split(r"\r?\n\r?\n(?=\S)", result.stdout):
            heading = block.strip().splitlines()[0] if block.strip() else ""
            if re.search(r"virtual|vethernet|hyper-v|docker|wsl|vpn|tailscale|wireguard|bluetooth|vmware|loopback", heading, re.I):
                continue
            for address in re.findall(r"IPv4[^:\r\n]*:\s*(\d+\.\d+\.\d+\.\d+)", block, re.I):
                ip = ipaddress.IPv4Address(address)
                if not (ip.is_loopback or ip.is_link_local):
                    yield address
    else:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as probe:
            try:
                probe.connect(("192.0.2.1", 9))
                yield probe.getsockname()[0]
            except OSError:
                return


class Collector(BaseHTTPRequestHandler):
    def setup(self):
        super().setup()
        self.connection.settimeout(10)

    def reply(self, body, code=200, kind="application/json"):
        payload = body.encode("utf-8") if isinstance(body, str) else json.dumps(body, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", f"{kind}; charset=utf-8")
        self.send_header("Content-Length", str(len(payload)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.end_headers()
        self.wfile.write(payload)

    def status(self):
        return {"targets": TARGETS, "order": list(TARGETS), "counts": {
            label: sum((self.server.out / "strokes" / label / (p.stem + ".json")).is_file()
                       for p in (self.server.out / label).glob("*.png") if p.stem.isdecimal())
            for label in TARGETS}}

    def do_GET(self):
        if self.path == "/":
            self.reply(PAGE, kind="text/html")
        elif self.path == "/status":
            self.reply(self.status())
        else:
            self.reply({"error": "Không tìm thấy."}, 404)

    def do_POST(self):
        if self.path not in ("/sample", "/finish"):
            self.reply({"error": "Không tìm thấy."}, 404)
            return
        origin = self.headers.get("Origin")
        if self.headers.get_content_type() != "application/json" or (origin and origin != "http://" + self.headers.get("Host", "")):
            self.reply({"error": "Yêu cầu phải đến từ trang thu nét."}, 403)
            return
        try:
            size = int(self.headers.get("Content-Length", 0))
            if not 0 < size <= MAX_BODY:
                raise ValueError("Dữ liệu gửi không hợp lệ hoặc quá lớn.")
            body = json.loads(self.rfile.read(size))
            if not isinstance(body, dict):
                raise ValueError("Dữ liệu gửi phải là một đối tượng JSON.")
            if self.path == "/finish":
                self.reply({"finished": True})
                threading.Thread(target=self.server.shutdown, daemon=True).start()
                return
            label, canvas, strokes = validated(body)
            image = raster_png(strokes, canvas)
            images = self.server.out / label
            raw = self.server.out / "strokes" / label
            images.mkdir(parents=True, exist_ok=True)
            raw.mkdir(parents=True, exist_ok=True)
            known = [int(p.stem) for folder, extension in ((images, "*.png"), (raw, "*.json"))
                     for p in folder.glob(extension) if p.stem.isdecimal()]
            sample = f"{max(known, default=0)+1:03}"
            metadata = dict(person=self.server.person, label=label, canvas=canvas, coordinate_origin="top-left",
                            captured_at_unix_ms=time.time_ns()//1_000_000, strokes=strokes)
            raw_tmp, png_tmp = raw / (sample + ".tmp"), images / (sample + ".tmp")
            raw_tmp.write_text(json.dumps(metadata, ensure_ascii=False), encoding="utf-8")
            png_tmp.write_bytes(image)
            raw_tmp.replace(raw / (sample + ".json"))
            png_tmp.replace(images / (sample + ".png"))
            self.reply(dict(self.status(), saved=sample), 201)
        except (KeyError, ValueError, TypeError) as error:
            self.reply({"error": str(error)}, 400)
        except OSError:
            self.reply({"error": "PC không ghi được mẫu. Hãy kiểm tra thư mục lưu trên PC."}, 500)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--port", type=int, default=18200)
    parser.add_argument("--person", help="ID người vẽ, mặc định lấy từ thư mục ptz-ext-<tên> hoặc dùng hau")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    with HTTPServer(("0.0.0.0", args.port), Collector) as server:
        server.out = args.out
        server.person = args.person or (args.out.name.removeprefix("ptz-ext-")
                                        if args.out.name.startswith("ptz-ext-") else "hau")
        port = server.server_port
        for address in dict.fromkeys(lan_addresses()):
            print(f"Điện thoại cùng Wi-Fi: http://{address}:{port}", flush=True)
        print(f"PC: http://127.0.0.1:{port} | Lưu tại {args.out}", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass


if __name__ == "__main__":
    __import__("sys").stdout.reconfigure(encoding="utf-8")
    main()
