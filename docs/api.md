# Backend API Contract (`plant-touch-zombie`)

Tài liệu hợp đồng API cho Unity `ApiClient` (`unity/Assets/Scripts/Network/ApiClient.cs`) và các công cụ kiểm thử / báo cáo.

## Quy ước chung

- **Base URL trên Azure**: `https://<label>.<region>.cloudapp.azure.com` (ví dụ: `https://ptz-api.southeastasia.cloudapp.azure.com`).
  - **Bắt buộc HTTPS trên Android**: Android mặc định chặn kết nối HTTP thuần (cleartext traffic). Khi trỏ `ApiClient.baseUrl` lên Azure VM, **phải dùng `https://`** (Caddy tự cấp chứng chỉ Let's Encrypt). Chỉ dùng `http://127.0.0.1:8000` khi test cục bộ trên Unity Editor.
- **Xác thực**: Mọi endpoint **trừ `GET /health`** đều yêu cầu header:
  ```http
  X-API-Key: <API_KEY>
  ```
- **Định dạng dữ liệu**: `Content-Type: application/json` cho các request có JSON body. Riêng `POST /players` hỗ trợ gọi **không có body** để tương thích ngược với `ApiClient` hiện tại.
- **Hằng số cấp độ**: `MAX_LEVEL = 6` (các giá trị `level` hợp lệ từ `1` đến `6`).
- **Mã lỗi chung**:
  - `401 Unauthorized`: Thiếu `X-API-Key`, sai `X-API-Key`, hoặc server chưa cấu hình `API_KEY`.
    ```json
    {"detail": "Invalid API key"}
    ```
  - `404 Not Found`: `player_id` không tồn tại.
    ```json
    {"detail": "Player not found"}
    ```
  - `422 Unprocessable Entity`: Dữ liệu đầu vào sai kiểu hoặc vi phạm ràng buộc (ví dụ `level` ngoài `1..6`, `strokes_correct > strokes_total`, `symbol_id` không hợp lệ).

---

## 1. `GET /health`

Kiểm tra trạng thái hoạt động của backend. **Không cần `X-API-Key`**.

- **Response `200 OK`**:
  ```json
  {"status": "ok"}
  ```
- **Ví dụ `curl`**:
  ```bash
  curl -s https://game.example.com/health
  ```

---

## 2. `POST /players`

Tạo người chơi mới và nhận `player_id` (UUID v4). Body là **tuỳ chọn** để tương thích ngược với `ApiClient` hiện tại.

- **Header**: `X-API-Key: <API_KEY>`
- **Body (tuỳ chọn)**:
  - Không gửi body (hoặc `{}`): `nickname` được lưu là `null`.
  - Có body:
    ```json
    {"nickname": "PlayerOne"}
    ```
    Ràng buộc: `nickname` là chuỗi dài `1..24` ký tự (hoặc `null`).
- **Response `201 Created`**:
  ```json
  {
    "player_id": "6133f28c-1740-4f26-bf91-bd10b4903b6a",
    "nickname": "PlayerOne"
  }
  ```
- **Mã lỗi**: `401`, `422` (nếu `nickname` rỗng, quá 24 ký tự, hoặc không phải chuỗi).
- **Ví dụ `curl`**:
  ```bash
  # Không có body (giống Unity ApiClient hiện tại)
  curl -s -X POST \
    -H "X-API-Key: replace-with-api-key" \
    https://game.example.com/players

  # Có nickname
  curl -s -X POST \
    -H "X-API-Key: replace-with-api-key" \
    -H "Content-Type: application/json" \
    -d '{"nickname": "PlayerOne"}' \
    https://game.example.com/players
  ```

---

## 3. `POST /players/{player_id}/scores`

Cập nhật điểm tốt nhất của một màn (giữ nguyên cho tương thích ngược). Chỉ ghi đè nếu `score` mới cao hơn, hoặc `score` bằng nhau nhưng `stars` mới cao hơn.

- **Header**: `X-API-Key: <API_KEY>`
- **Body**:
  ```json
  {
    "map": 1,
    "stage": 1,
    "score": 150,
    "stars": 3
  }
  ```
  Ràng buộc: dùng cặp `map`/`stage` hoặc `level` cũ theo quy ước chung; `score`: int `0..2147483647`; `stars`: int `0..3`.
- **Response `200 OK`**:
  ```json
  {"status": "ok"}
  ```
- **Mã lỗi**: `401`, `404`, `422`.
- **Ví dụ `curl`**:
  ```bash
  curl -s -X POST \
    -H "X-API-Key: replace-with-api-key" \
    -H "Content-Type: application/json" \
    -d '{"level": 1, "score": 150, "stars": 3}' \
    https://game.example.com/players/<player_id>/scores
  ```

---

## 4. `GET /players/{player_id}/progress`

Lấy danh sách điểm tốt nhất theo từng màn của người chơi, sắp xếp theo `level` tăng dần.

- **Header**: `X-API-Key: <API_KEY>`
- **Response `200 OK`**:
  ```json
  {
    "levels": [
      {"map": 1, "stage": 1, "level": 1, "score": 150, "stars": 3},
      {"map": 2, "stage": 2, "level": 8, "score": 220, "stars": 2}
    ]
  }
  ```
- **Mã lỗi**: `401`, `404`.
- **Ví dụ `curl`**:
  ```bash
  curl -s \
    -H "X-API-Key: replace-with-api-key" \
    https://game.example.com/players/<player_id>/progress
  ```

---

## 5. `POST /players/{player_id}/runs`

Gửi kết quả chi tiết **sau mỗi lần kết thúc màn chơi** (cả thắng lẫn thua).

- **Hành vi**:
  - Lưu một dòng mới vào bảng `runs`.
  - Nếu có `symbols`, cộng dồn `correct` và `wrong` vào bảng `symbol_stats` theo `(player_id, symbol_id)`.
  - Nếu `won == true`, tự động cập nhật điểm tốt nhất của màn vào bảng `scores` theo đúng quy tắc điểm cao hơn thắng (bằng điểm thì nhiều sao hơn). Nếu `won == false`, **không** cập nhật `scores`.
- **Header**: `X-API-Key: <API_KEY>`
- **Body**:
  ```json
  {
    "map": 1,
    "stage": 1,
    "won": true,
    "score": 250,
    "stars": 3,
    "duration_s": 45.5,
    "strokes_total": 12,
    "strokes_correct": 10,
    "mistakes": 2,
    "zombies_killed": 15,
    "symbols": {
      "circle": {"correct": 6, "wrong": 1},
      "lightning": {"correct": 4, "wrong": 1}
    }
  }
  ```
  - **Ràng buộc**:
    - `map` v? `stage`, ho?c `level` cho client c?, theo quy ??c chung
    - `won`: bool (`true` / `false`)
    - `score`: int `0..2147483647`
    - `stars`: int `0..3`
    - `duration_s`: float hữu hạn `0..86400` giây
    - `strokes_total`: int `0..2147483647`
    - `strokes_correct`: int `0..2147483647` và `strokes_correct <= strokes_total`
    - `mistakes`: int `0..2147483647`
    - `zombies_killed`: int `0..2147483647`
    - `symbols`: object tuỳ chọn, tối đa `32` khoá; mỗi khoá `symbol_id` chỉ gồm chữ cái ASCII (`A-Z`, `a-z`), dài `1..16` ký tự; mỗi giá trị gồm `correct` và `wrong` là số nguyên trong `0..2147483647`.
- **Response `201 Created`**:
  ```json
  {"run_id": 1}
  ```
- **Mã lỗi**: `401`, `404`, `422`.
- **Ví dụ `curl` (gửi sau khi kết thúc một màn)**:
  ```bash
  curl -s -X POST \
    -H "X-API-Key: replace-with-api-key" \
    -H "Content-Type: application/json" \
    -d '{
      "map": 1,
      "stage": 1,
      "won": true,
      "score": 250,
      "stars": 3,
      "duration_s": 45.5,
      "strokes_total": 12,
      "strokes_correct": 10,
      "mistakes": 2,
      "zombies_killed": 15,
      "symbols": {
        "circle": {"correct": 6, "wrong": 1},
        "lightning": {"correct": 4, "wrong": 1}
      }
    }' \
    https://game.example.com/players/<player_id>/runs
  ```

---

## 6. `GET /players/{player_id}/stats`

Lấy thống kê tổng hợp của một người chơi, điểm tốt nhất theo màn và độ chính xác theo từng ký hiệu.

- **Header**: `X-API-Key: <API_KEY>`
- **Response `200 OK`**:
  ```json
  {
    "player_id": "6133f28c-1740-4f26-bf91-bd10b4903b6a",
    "nickname": "PlayerOne",
    "total_runs": 3,
    "wins": 2,
    "total_playtime_s": 153.0,
    "strokes_total": 25,
    "strokes_correct": 20,
    "accuracy": 0.8,
    "zombies_killed": 25,
    "best": [
      {"map": 1, "stage": 1, "level": 1, "score": 250, "stars": 3}
    ],
    "symbols": [
      {"symbol_id": "circle", "correct": 10, "wrong": 1, "accuracy": 0.9090909090909091},
      {"symbol_id": "lightning", "correct": 5, "wrong": 4, "accuracy": 0.5555555555555556}
    ]
  }
  ```
  - Lưu ý: `accuracy` bằng `strokes_correct / strokes_total`, hoặc `null` nếu chưa có nét vẽ nào (`strokes_total == 0`). Tương tự, `accuracy` của mỗi symbol là `null` nếu `correct + wrong == 0`.
- **Mã lỗi**: `401`, `404`.
- **Ví dụ `curl`**:
  ```bash
  curl -s \
    -H "X-API-Key: replace-with-api-key" \
    https://game.example.com/players/<player_id>/stats
  ```

---

## 7. `GET /stats/overview`

Thống kê toàn hệ thống (dùng cho báo cáo và demo). Danh sách `symbols` được sắp xếp theo `accuracy` **tăng dần** để dễ nhận diện các ký hiệu model nhận dạng kém nhất.

- **Header**: `X-API-Key: <API_KEY>`
- **Response `200 OK`**:
  ```json
  {
    "players": 2,
    "runs": 4,
    "wins": 2,
    "accuracy": 0.6,
    "symbols": [
      {"symbol_id": "triangle", "correct": 2, "wrong": 4, "accuracy": 0.3333333333333333},
      {"symbol_id": "square", "correct": 2, "wrong": 2, "accuracy": 0.5},
      {"symbol_id": "circle", "correct": 5, "wrong": 0, "accuracy": 1.0}
    ]
  }
  ```
- **Mã lỗi**: `401`.
- **Ví dụ `curl`**:
  ```bash
  curl -s \
    -H "X-API-Key: replace-with-api-key" \
    https://game.example.com/stats/overview
  ```

---

## Gợi ý tích hợp cho Unity `ApiClient`

1. Giữ nguyên luồng `EnsurePlayer` (`GET /health` → `POST /players` không body nếu chưa có `PlayerId`), vì backend vẫn hỗ trợ hoàn toàn.
2. Khi kết thúc mỗi màn (thắng hoặc thua), gom các bộ đếm trong màn (`duration_s`, `strokes_total`, `strokes_correct`, `mistakes`, `zombies_killed`, và số lần đúng/sai theo từng `symbol_id`) rồi gửi `POST /players/{player_id}/runs` với `Content-Type: application/json` và `X-API-Key`. Khi `won == true`, endpoint `/runs` đã tự cập nhật bảng `scores`, không cần gọi thêm `/scores`.
3. Khi build APK Android kết nối Azure, đặt `ApiClient.baseUrl = "https://<label>.<region>.cloudapp.azure.com"` (tuyệt đối không dùng `http://`).
