# 📘 GIÁO TRÌNH GAME BACKEND THỰC CHIẾN CHO NGƯỜI MỚI
*(Học trực tiếp qua mã nguồn dự án **LearnBackend** — ASP.NET Core .NET 10, PostgreSQL, Redis, SignalR & MoonSharp Lua)*

---

> **Lời nhắn cho người mới bắt đầu:**
> Bạn không cần phải thuộc lòng lý thuyết khô khan trước khi đọc tài liệu này. Mỗi khái niệm trong giáo trình đều đi theo đúng 3 bước:
> 1. **Câu chuyện đời thường / Tình huống trong game** *(Tại sao không có nó thì game sẽ sập hoặc bị hack?)*
> 2. **Nguyên lý giải quyết** *(Bằng tiếng Việt dễ hiểu, kèm sơ đồ minh họa)*
> 3. **Chỉ tận tay dòng code thật trong dự án** *(Để bạn mở file ra xem cách viết thực tế)*

---

## 🗺️ MỤC LỤC

- [Phần 0. Nhập Môn: Backend Làm Gì & Bản Đồ Dự Án](#phần-0-nhập-môn-backend-làm-gì--bản-đồ-dự-án)
- [Chương 1 (Stage 1). Cửa Ngõ Hệ Thống: Bảo Mật, Thể Lực "Tính Lười" & Sổ Cái Tiền Tệ](#chương-1-stage-1-cửa-ngõ-hệ-thống-bảo-mật-thể-lực-tính-lười--sổ-cái-tiền-tệ)
- [Chương 2 (Stage 2). Vòng Lặp Cốt Lõi: Kiến Trúc 3 Lớp, Chống Gian Lận & Chiến Đấu Lua](#chương-2-stage-2-vòng-lặp-cốt-lõi-kiến-trúc-3-lớp-chống-gian-lận--chiến-đấu-lua)
- [Chương 3 (Stage 3). Giữ Chân Người Chơi: Gacha Pity, Reset Ngày, Event Bus & Thư Toàn Server](#chương-3-stage-3-giữ-chân-người-chơi-gacha-pity-reset-ngày-event-bus--thư-toàn-server)
- [Chương 4 (Stage 4A). Xã Hội & Thời Gian Thực: Đấu Trường Elo, Boss Bang Hội & WebSocket Chat](#chương-4-stage-4a-xã-hội--thời-gian-thực-đấu-trường-elo-boss-bang-hội--websocket-chat)
- [Chương 5 (Stage 4B). Chịu Tải Lớn (Scale-Out): Khi 1 Máy Chủ Không Còn Đủ](#chương-5-stage-4b-chịu-tải-lớn-scale-out-khi-1-máy-chủ-không-còn-đủ)
- [Chương 6 (Stage 5A). Kiến Trúc Gameplay Nâng Cao (Tinh Hoa từ ET & Edelstein)](#chương-6-stage-5a-kiến-trúc-gameplay-nâng-cao-tinh-hoa-từ-et--edelstein)
- [Chương 7. Lộ Trình Tự Học 7 Buổi & Bài Tập Thực Hành Có Hướng Dẫn](#chương-7-lộ-trình-tự-học-7-buổi--bài-tập-thực-hành-có-hướng-dẫn)
- [Phụ Lục. Từ Điển Thuật Ngữ Backend Bỏ Túi](#phụ-lục-từ-điển-thuật-ngữ-backend-bỏ-túi)

---

## Phần 0. Nhập Môn: Backend Làm Gì & Bản Đồ Dự Án

### 0.1. Client vs Backend: Luật vàng "Không bao giờ tin Client"
Khi bạn chơi một tựa game trên điện thoại hay trình duyệt:
- **Client (Frontend / Unity / [wwwroot/index.html](../wwwroot/index.html))**: Là phần hình ảnh, nút bấm, âm thanh nằm trên máy của người chơi. Vì nằm trên máy người chơi, kẻ gian có thể dùng công cụ (như Cheat Engine, sửa gói tin mạng) để chỉnh sửa mọi con số trên máy họ.
- **Backend (Server — toàn bộ code C# trong dự án này)**: Là "Trọng tài tối cao" đặt trên máy chủ của nhà phát hành.

> **Luật vàng số 1 — Server-Authoritative (Server nắm quyền quyết định):**
> Client chỉ được phép gửi **"Ý định"** *(“Tôi muốn đánh ải 1-1”, “Tôi muốn quay Gacha 10 lần”)*.
> Backend tự kiểm tra thể lực, tự kiểm tra tiền, tự tung xúc xắc rơi đồ, tự lưu vào cơ sở dữ liệu rồi mới báo kết quả về cho Client hiển thị.

---

### 0.2. Bản đồ thư mục dự án `LearnBackend`
Dự án được tổ chức theo kiến trúc **Modular Monolith** *(Một khối ứng dụng duy nhất dễ chạy, nhưng bên trong chia thành từng ngăn Module rõ ràng như các phòng ban trong công ty)*:

```text
LearnBackend/
├── Program.cs                 # "Tổng đài chính": Khởi động server, lắp ráp Database, Redis, Bảo mật & Middleware
├── Common/                    # Bộ công cụ dùng chung cho toàn dự án
│   ├── Middleware/            # Các "trạm gác" kiểm tra mọi request (Bắt lỗi, Khóa người chơi, Chống trùng lặp)
│   ├── Events/                # Loa nội bộ (Event Bus) giúp các Module nói chuyện gián tiếp
│   ├── Numeric/               # Hệ thống tính chỉ số 5 tầng chuẩn RPG (Stage 5A)
│   ├── Pipelines/             # Dây chuyền xử lý sự kiện có độ ưu tiên & chặn luồng (Stage 5A)
│   └── Conditions/            # Bộ đọc biểu thức điều kiện mở khóa từ JSON (Stage 5A)
├── Infrastructure/            # Hạ tầng kỹ thuật bên dưới
│   ├── Persistence/           # GameDbContext.cs — Cấu hình bảng Cơ sở dữ liệu (SQLite / PostgreSQL)
│   ├── Redis/                 # Khóa phân tán & chống trùng giao dịch trên Redis
│   └── Security/              # Băm mật khẩu & tạo thẻ căn cước JWT
├── Modules/                   # Từng tính năng nghiệp vụ của Game (Mỗi thư mục là 1 phòng ban độc lập!)
│   ├── Auth/                  # Đăng ký, Đăng nhập, Cấp lại Token
│   ├── Player/                # Hồ sơ, Thể lực (Stamina), Sổ cái tiền tệ
│   ├── MasterData/            # Đọc dữ liệu thiết kế game từ file JSON lên RAM
│   ├── Hero/                  # Tướng, Lên cấp tướng, Xếp đội hình
│   ├── Inventory/             # Túi nguyên liệu, Mặc đồ, Đập đồ (+1, +2...)
│   ├── Battle/                # Động cơ đánh theo lượt + chạy kỹ năng bằng ngôn ngữ Lua
│   ├── Gacha/                 # Triệu hồi tướng & cơ chế Bảo hiểm (Soft/Hard Pity)
│   ├── Shop/                  # Cửa hàng giới hạn mua theo ngày
│   ├── Quest/                 # Nhiệm vụ hằng ngày
│   ├── Mail/                  # Hòm thư toàn máy chủ
│   ├── Arena/                 # Đấu trường PvP tính điểm Elo & Bảng xếp hạng
│   └── Guild/                 # Bang hội & Đánh Boss Bang chung
├── Hubs/                      # GameHub.cs — Kênh chat thế giới & thông báo trực tiếp qua WebSocket (SignalR)
├── Data/                      # Dữ liệu thiết kế game (JSON) và kịch bản kỹ năng (.lua)
└── LearnBackend.Tests/        # Bộ bài kiểm tra tự động (Unit Tests) đảm bảo code không bị hỏng
```

---

### 0.3. Hành trình của 1 Request qua các "Trạm Gác" (Middleware Pipeline)
Mỗi khi người chơi bấm nút gọi API (ví dụ `POST /api/battle/run`), yêu cầu đó không chạy thẳng vào code đánh trận ngay, mà phải đi qua hàng loạt **Trạm Gác (Middleware)** được xếp thứ tự cực kỳ chặt chẽ ở cuối file [Program.cs](../Program.cs):

```mermaid
flowchart LR
    C["📱 Client bấm nút"] --> M1["1. ExceptionHandling\n(Bắt mọi lỗi trả JSON đẹp)"]
    M1 --> M2["2. RateLimiter\n(Chống spam quá 120 lần/phút)"]
    M2 --> M3["3. Authentication\n(Kiểm tra thẻ JWT xem là ai)"]
    M3 --> M4["4. PlayerLock\n(Khóa tài khoản: xử lý từng việc 1)"]
    M4 --> M5["5. Idempotency\n(Chống trừ tiền 2 lần khi lag mạng)"]
    M5 --> CTRL["6. Controller & Service\n(Xử lý logic Game + Lưu DB)"]
```

> 💡 **Tại sao thứ tự trong [Program.cs](../Program.cs) lại quan trọng?**
> Phải qua trạm `Authentication` trước thì mới biết người gửi là `PlayerId` nào; biết `PlayerId` rồi thì trạm `PlayerLock` mới khóa đúng người đó lại; khóa xong xuôi rồi thì trạm `Idempotency` mới kiểm tra an toàn xem giao dịch này đã làm chưa! Đảo lộn thứ tự là hỏng ngay.

---

## Chương 1 (Stage 1). Cửa Ngõ Hệ Thống: Bảo Mật, Thể Lực "Tính Lười" & Sổ Cái Tiền Tệ

### 1.1. Băm mật khẩu (`PasswordHasher`) — Không bao giờ lưu mật khẩu thật!
- **Tình huống:** Nếu lưu thẳng mật khẩu `"123456"` vào Database, lỡ lộ file Database là hacker lấy sạch tài khoản người chơi.
- **Giải pháp trong code ([Infrastructure/Security/PasswordHasher.cs](../Infrastructure/Security/PasswordHasher.cs)):**
  - Dùng thuật toán **PBKDF2-SHA256** trộn mật khẩu với một chuỗi ngẫu nhiên gọi là **Salt (Muối)** rồi xay nhuyễn 100.000 vòng ra một chuỗi không thể dịch ngược.
  - Hai người cùng đặt mật khẩu `"Password123!"` vẫn tạo ra 2 chuỗi Hash hoàn toàn khác nhau nhờ `Salt` khác nhau!

### 1.2. `JWT Access Token` & `Refresh Token Rotation`
- **Tình huống:** HTTP là giao thức "não cá vàng" (Stateless) — gửi xong request trước là quên luôn bạn là ai ở request sau. Nhưng chẳng lẽ bấm nút nào cũng bắt gửi lại tài khoản + mật khẩu?
- **Giải pháp ([Modules/Auth/AuthService.cs](../Modules/Auth/AuthService.cs)):**
  1. Khi đăng nhập thành công, Server phát cho Client 2 tấm thẻ:
     - **`AccessToken` (JWT)**: Như **vé vào cổng công viên**, có chữ ký mật mã của Server, hạn ngắn (ví dụ 60 phút). Bên trong vé ghi sẵn `PlayerId`. Mỗi lần gọi API, Client kẹp vé này vào header `Authorization: Bearer <token>`, Server nhìn chữ ký là biết ngay của ai mà **không cần tra lại Database**!
     - **`RefreshToken`**: Như **phiếu đổi vé mới**, hạn dài (7–30 ngày), được băm SHA-256 lưu trong bảng `RefreshTokens`.
  2. **Cơ chế Rotation (Xoay vòng chống trộm)**: Khi `AccessToken` hết hạn, Client mang `RefreshToken` lên đổi vé mới (`POST /api/auth/refresh`). Ngay lúc đó, Server **hủy phiếu cũ và phát phiếu mới**. Nếu kẻ gian trộm được phiếu cũ mang lên dùng lại, Server phát hiện phiếu đã bị thu hồi và lập tức chặn đứng!

### 1.3. Hồi Thể Lực bằng kỹ thuật "Lazy Calculation" (Tính Lười)
- **Câu hỏi kinh điển khi phỏng vấn Game Backend:**
  *“Game có 500.000 người chơi, cứ 5 phút hồi 1 Stamina (tối đa 100). Chẳng lẽ cứ mỗi giây phải chạy vòng lặp cập nhật Database cho 500.000 người?”*
  → Nếu làm vậy, Database sẽ quá tải chết ngay cả khi... chẳng có ai đang online!
- **Giải pháp thông minh ([Modules/Player/StaminaCalculator.cs](../Modules/Player/StaminaCalculator.cs)):**
  - Server **không chạy bất kỳ bộ đếm ngầm nào cả!**
  - Trong bảng `Players` ([PlayerProfile.cs](../Modules/Player/Entities/PlayerProfile.cs)), ta chỉ lưu đúng 2 cột:
    1. `StoredStamina`: Số thể lực lần cuối cùng kiểm tra (ví dụ `50`).
    2. `LastStaminaUpdatedAtUtc`: Mốc thời gian lần cuối đó (ví dụ `10:00:00`).
  - Đến `10:17:00` (17 phút = 1020 giây sau), người chơi mở game hoặc bấm đánh ải. Lúc này hàm `StaminaCalculator.Calculate()` mới lấy máy tính ra bấm:
    - `1020 giây / 300 giây = 3 điểm` (dư `120 giây`).
    - Thể lực hiện tại = `50 + 3 = 53`, mốc thời gian cập nhật dời lên `10:15:00` (giữ nguyên `120 giây` lẻ để còn `180 giây` nữa hồi điểm thứ 54, người chơi không bị mất oan giây nào!).

### 1.4. Database Transaction & Sổ Cái Kinh Tế (`CurrencyLedger`)
- **Tình huống:** Khi nâng cấp tướng tốn 100 Vàng: nếu vừa trừ 100 Vàng xong thì mất điện trước khi kịp cộng cấp cho tướng, người chơi mất tiền oan! Ngoài ra, nếu ngày mai người chơi khiếu nại *"Sao tự nhiên tôi mất 500 Kim Cương?"*, bạn lấy gì đối chứng?
- **Giải pháp (xem ví dụ trong [Modules/Hero/HeroService.cs](../Modules/Hero/HeroService.cs)):**
  1. **Transaction (`await using var tx = await db.Database.BeginTransactionAsync(ct)`)**: Gom mọi bước *(trừ Vàng + trừ Bình EXP + tăng Level tướng + ghi sổ cái)* vào **1 chiếc hộp nguyên tử**. Hoặc thành công tất cả (`CommitAsync`), hoặc nếu có bất kỳ lỗi nào ở giữa thì quay ngược thời gian về như chưa có gì xảy ra (`Rollback`).
  2. **Sổ cái `CurrencyLedger` ([CurrencyLedger.cs](../Modules/Player/Entities/CurrencyLedger.cs))**: Giống sao kê ngân hàng — mọi biến động `+`/`-` của `Gold` hay `Gems` đều ghi lại `Delta`, `BalanceAfter`, `Reason` (`"StageClear"`, `"GachaPull"`, `"ShopPurchase"`...) để kiểm toán và truy vết bug/gian lận 100%.

---

## Chương 2 (Stage 2). Vòng Lặp Cốt Lõi: Kiến Trúc 3 Lớp, Chống Gian Lận & Chiến Đấu Lua

### 2.1. Phân biệt `Master Data` và `Player Data`
Trong mọi game chuyên nghiệp, dữ liệu luôn chia làm 2 nửa tách biệt:

| Loại dữ liệu | Ý nghĩa | Lưu ở đâu trong `LearnBackend`? |
|---|---|---|
| **Master Data** *(Dữ liệu tĩnh)* | Thông số gốc của Tướng, Quái, Màn chơi, Giá đồ Shop — giống nhau cho mọi người chơi. | File JSON trong [Data/MasterData/](../Data/MasterData/), nạp 1 lần lên RAM bằng `FrozenDictionary` trong [MasterDataStore.cs](../Modules/MasterData/MasterDataStore.cs) để đọc nhanh tức thì (`O(1)`). |
| **Player Data** *(Dữ liệu động)* | Ai đang có bao nhiêu Vàng, Tướng cấp mấy, Túi có món gì — mỗi người chơi một khác. | Lưu trong SQLite / PostgreSQL qua [GameDbContext.cs](../Infrastructure/Persistence/GameDbContext.cs). |

> 💡 **Tại sao không lưu thông số gốc của Tướng chung vào bảng `PlayerHeroes` của từng người?**
> Vì nếu ngày mai nhà phát hành muốn cân bằng game (tăng máu gốc của Arthur từ `1200` lên `1300`), chỉ cần sửa 1 dòng trong [heroes.json](../Data/MasterData/heroes.json) thay vì phải sửa hàng triệu dòng trong Database!

---

### 2.2. Mô hình 3 lớp: `Controller` → `Service` → `DbContext` + `DTO`
Hãy xem thư mục [Modules/Inventory/](../Modules/Inventory/):
1. **`InventoryController.cs` (Lễ tân)**: Chỉ nhận HTTP request từ khách, lấy `playerId` từ thẻ JWT, gọi cho `InventoryService` làm việc, rồi gói kết quả vào khuôn chuẩn [`ApiResponse<T>`](../Common/DTOs/ApiResponse.cs) trả về. Lễ tân **không tự tính toán tiền nong**.
2. **`InventoryService.cs` (Đầu bếp xử lý nghiệp vụ)**: Chứa toàn bộ luật chơi — kiểm tra đồ này có thuộc sở hữu của người chơi không, đủ Đá Cường Hóa không, tính chỉ số cộng thêm...
3. **`DTO` (`InventoryDtos.cs` — Khay thức ăn bưng ra bàn)**: Không bao giờ bê nguyên nồi thịt sống (`Entity` của Database) trả thẳng ra API, mà chỉ nhặt đúng những thông tin Client cần xem bỏ vào các `record` DTO gọn sạch, an toàn.

---

### 2.3. Hai lá chắn sống còn: `PlayerLock` và `Idempotency`

#### Lá chắn 1: Chống Race Condition bằng `PlayerLockMiddleware`
- **Thảm họa thực tế:** Người chơi còn đúng `100 Gems`. Họ dùng phần mềm bắn **2 request quay Gacha cùng một mili-giây**:
  - Request A đọc DB thấy `Gems = 100` (Hợp lệ!).
  - Request B (chạy song song lúc A chưa kịp lưu) cũng đọc DB thấy `Gems = 100` (Cũng hợp lệ!).
  - Cả hai cùng trừ tiền và trả thưởng → Người chơi tốn 100 Gems nhưng nhận được 2 lần tướng! Hiện tượng này gọi là **Race Condition (Điều kiện tranh chấp)**.
- **Cách chặn đứng ([Common/Middleware/PlayerLockMiddleware.cs](../Common/Middleware/PlayerLockMiddleware.cs)):**
  - Mọi request làm thay đổi dữ liệu (`POST`, `PUT`, `PATCH`, `DELETE`) của cùng một `PlayerId` bắt buộc phải **xếp hàng đi qua cửa xoay từng người một** (`lockManager.AcquireAsync(playerId)`). Request B phải đứng đợi Request A lưu DB xong xuôi mới được vào — lúc đó B đọc DB thấy `Gems = 0` nên bị từ chối ngay!

#### Lá chắn 2: Chống trừ tiền đúp khi rớt mạng bằng `IdempotencyMiddleware`
- **Thảm họa thực tế:** Người chơi đi thang máy sóng yếu, bấm nút *"Nạp Thể Lực (-50 Gems)"*. Server đã trừ 50 Gems xong rồi, nhưng đường truyền về điện thoại bị đứt nên điện thoại tưởng chưa gửi được, tự động gửi lại lần 2 → Mất 100 Gems!
- **Cách chặn đứng ([Common/Middleware/IdempotencyMiddleware.cs](../Common/Middleware/IdempotencyMiddleware.cs)):**
  - Khi bấm nút, Client tạo sẵn một mã duy nhất gắn vào header `X-Idempotency-Key: abc-123`.
  - Lần 1 thành công, Server lưu lại bản nháp câu trả lời gắn với mã `abc-123` trong 10 phút.
  - Nếu Client gửi lại đúng mã `abc-123`, Server **không chạy lại hàm trừ tiền nữa**, mà lấy ngay câu trả lời cũ trả về kèm dấu `X-Idempotency-Replayed: true`!

---

### 2.4. Động cơ Chiến Đấu Tất Định (`Deterministic Combat`) & Lua Sandbox
Hãy mở [Modules/Battle/Engine/TurnBasedCombatEngine.cs](../Modules/Battle/Engine/TurnBasedCombatEngine.cs) và [LuaSkillRunner.cs](../Modules/Battle/Engine/LuaSkillRunner.cs):
1. **Tất định (`Deterministic` nhờ `Random(seed)`)**:
   - Mọi pha tung xúc xắc chí mạng hay đóng băng đều dùng bộ sinh số ngẫu nhiên khởi tạo từ một con số `seed` cố định (ví dụ `seed = 20261122`).
   - Cùng Đội hình + Cùng Quái + Cùng `seed` → chạy lại 1.000 lần vẫn ra **chính xác từng giọt máu, từng lượt đánh giống hệt nhau**! Nhờ vậy bạn chỉ cần lưu con số `RandomSeed` là có thể phát lại (Replay) cả trận đấu hoặc kiểm tra lỗi cực dễ.
2. **Viết kỹ năng bằng Lua trong hộp cát an toàn (`MoonSharp Sandbox`)**:
   - Các chiêu thức nằm ở [Data/Scripts/Skills/*.lua](../Data/Scripts/Skills/). Game Designer có thể tự viết logic chiêu mới (như cầu lửa, hồi máu, dựng khiên) bằng ngôn ngữ Lua ngắn gọn.
   - **An toàn tuyệt đối:** Chạy bằng chế độ `CoreModules.Preset_SoftSandbox` (cấm hoàn toàn lệnh đọc/xóa file hay gọi hệ điều hành) và bọc nhân vật qua [`LuaUnitProxy`](../Modules/Battle/Engine/LuaSkillRunner.cs) chỉ đọc — file Lua không thể tự ý gán `target.hp = -999999`, mà bắt buộc phải gọi hàm C# `ctx:deal_damage(...)` để C# kiểm tra giáp và khiên!
   - **Tối ưu hiệu năng bằng Object Pool (`ConcurrentBag<CompiledSkillVm>`)**: Thay vì mỗi lượt đánh lại phải đọc và dịch lại file `.lua` từ đầu (rất tốn CPU và RAM), Server biên dịch sẵn các máy ảo Lua bỏ vào "hồ cho mượn" (`_vmPools`). Đánh xong trả lại hồ để trận khác mượn dùng tiếp!

---

## Chương 3 (Stage 3). Giữ Chân Người Chơi: Gacha Pity, Reset Ngày, Event Bus & Thư Toàn Server

### 3.1. Toán học Gacha Soft Pity & Hard Pity
Mở [Modules/Gacha/GachaRoller.cs](../Modules/Gacha/GachaRoller.cs) và [banners.json](../Data/MasterData/banners.json):
- Tỉ lệ gốc ra tướng 5★ là `5%` (`0.05`). Nếu xui xẻo quay mãi không ra, người chơi sẽ chán bỏ game.
- **Soft Pity (Bảo hiểm mềm — từ lượt thứ 7)**: Mỗi lượt trượt tiếp theo được cộng dồn thêm `+15%` tỉ lệ nổ 5★ (Lượt 7: `20%`, Lượt 8: `35%`, Lượt 9: `50%`).
- **Hard Pity (Bảo hiểm cứng — lượt thứ 10)**: Tỉ lệ ép thẳng lên `100%` — chắc chắn ra 5★! Ngay khi nổ 5★, bộ đếm `PityCounter` của người chơi đó quay về `0`.

### 3.2. Reset giới hạn mua Shop hằng ngày mà không cần Cronjob
Mở [Modules/Shop/ShopService.cs](../Modules/Shop/ShopService.cs):
- Thay vì nửa đêm 00:00 phải chạy lệnh xóa sạch bảng lịch sử mua hàng, bảng `PlayerShopPurchases` gắn kèm cột **`PeriodKey`** có giá trị là ngày hôm nay theo giờ chuẩn quốc tế UTC: `DateTime.UtcNow.ToString("yyyy-MM-dd")` (ví dụ `"2026-11-29"`).
- Hôm nay mua hết `3/3` lượt của khóa `"2026-11-29"`. Đúng 00:00:00 ngày mai, `PeriodKey` tự đổi thành `"2026-11-30"` → truy vấn sang ngày mới tự động thấy `0/3` lượt mua, vừa chính xác tuyệt đối đến từng mili-giây, vừa giữ lại được lịch sử mua hàng các ngày trước!

### 3.3. Kiến trúc giảm phụ thuộc với `Domain Event Bus`
- **Vấn đề:** Khi người chơi đánh thắng ải (`BattleService`), quay Gacha (`GachaService`), hoặc mua đồ (`ShopService`), tiến độ **Nhiệm vụ hằng ngày (`QuestService`)** đều phải tăng lên. Nếu trong `BattleService` ta gọi trực tiếp `questService`, sau này thêm Thành Tựu, Battle Pass, Thống Kê... thì `BattleService` sẽ phình to và rối như tơ vò!
- **Giải pháp ([Common/Events/InProcessGameEventBus.cs](../Common/Events/InProcessGameEventBus.cs) & [QuestService.cs](../Modules/Quest/QuestService.cs)):**
  - `BattleService` đánh thắng xong chỉ việc bắc loa thông báo: *"Này, người chơi X vừa qua ải đấy nhé!"* (`eventBus.PublishAsync(new StageClearedEvent(...))`), rồi làm tiếp việc của mình, chẳng cần biết ai đang nghe.
  - Ở bên kia, `QuestEventHandlers` đăng ký lắng nghe sự kiện đó và âm thầm cộng tiến độ nhiệm vụ. Hai module hoàn toàn tách rời nhau (Decoupled)!

### 3.4. Hòm thư toàn Server (`Fan-out on Read`)
Mở [Modules/Mail/MailService.cs](../Modules/Mail/MailService.cs):
- Khi Admin muốn gửi thư *"Đền bù bảo trì +500 Vàng"* cho toàn bộ 1 triệu người chơi:
  - **Cách làm sai lầm (Fan-out on Write):** Chạy vòng lặp `INSERT` 1.000.000 lá thư vào hòm thư từng người → Treo cứng Database, trong đó 800.000 tài khoản đã nghỉ game chẳng bao giờ mở ra đọc!
  - **Cách làm chuẩn (Fan-out on Read):** Chỉ tạo **đúng 1 dòng duy nhất** trong bảng `GlobalMails`. Khi người chơi A mở hòm thư, Server lấy danh sách `GlobalMails` còn hạn đối chiếu với bảng `PlayerGlobalMailClaims` *(những thư người A đã bấm nhận)*. Ai bấm nhận quà thì mới ghi 1 dòng vào `PlayerGlobalMailClaims`!

---

## Chương 4 (Stage 4A). Xã Hội & Thời Gian Thực: Đấu Trường Elo, Boss Bang Hội & WebSocket Chat

### 4.1. Đấu Trường Async PvP & Điểm xếp hạng Elo
Mở [Modules/Arena/EloCalculator.cs](../Modules/Arena/EloCalculator.cs) và [ArenaService.cs](../Modules/Arena/ArenaService.cs):
- **Async PvP (PvP bất đồng bộ):** Bạn không cần chờ đối thủ online mới đánh được. Server đọc đội hình phòng thủ + trang bị của đối thủ từ Database ra dựng thành `CombatUnit` rồi cho đánh tự động với đội hình của bạn.
- **Công thức Elo (chuẩn cờ vua quốc tế):** Nếu bạn thắng người có điểm cao hơn mình nhiều → được cộng rất nhiều điểm; ngược lại nếu thắng người yếu hơn nhiều → chỉ được cộng ít điểm.

### 4.2. Chống xung đột khi 50 người cùng đánh 1 con Boss (`Optimistic Concurrency`)
- **Tình huống:** Con Boss Bang Hội (`Guild.BossCurrentHp`) là tài sản **dùng chung** của cả bang (`PlayerLock` chỉ khóa riêng từng cá nhân, không khóa cả bang!). Nếu Thành viên A và Thành viên B cùng chém con Boss đang còn `200 HP` cùng một lúc: cả hai cùng thấy Boss chết và cả hai cùng nhận giải thưởng **Last Hit +300 Kim Cương**!
- **Giải pháp Khóa Lạc Quan ([Modules/Guild/Entities/GuildEntities.cs](../Modules/Guild/Entities/GuildEntities.cs) & [GuildService.cs](../Modules/Guild/GuildService.cs)):**
  - Bảng `Guilds` có cột `[ConcurrencyCheck] public int BossVersion`.
  - Lúc A và B cùng đọc Boss ra, cả hai đều thấy `BossVersion = 5`.
  - A lưu xong trước, tăng `BossVersion` lên `6` và ăn giải Last Hit.
  - Mili-giây sau B lưu xuống DB: EF Core kiểm tra thấy `BossVersion` trong DB đã là `6` (khác số `5` lúc B đọc!) nên ném ra `DbUpdateConcurrencyException`. Vòng lặp `retry` trong `GuildService` lập tức hủy lượt nháp của B, tải lại con Boss mới (lúc này đã lên Lv.2 đầy máu) và tính lại sát thương của B lên con Boss mới một cách mượt mà!

### 4.3. Kênh Chat Thời Gian Thực & Chống Bão Mạng (`SignalR Channels`)
Mở [Hubs/GameHub.cs](../Hubs/GameHub.cs):
- **HTTP** giống như gửi thư tay (hỏi 1 câu, trả lời 1 câu rồi ngắt). Muốn Server chủ động đẩy tin nhắn chat hoặc thông báo *"🔥 Người chơi X vừa quay trúng tướng 5★!"* ngay lập tức xuống màn hình mọi người, ta dùng **WebSocket (SignalR)**.
- **Bài toán Bão Broadcast $O(N^2)$:** Nếu 10.000 người đứng chung 1 phòng chat, cứ mỗi giây có 100 người nhắn tin và mỗi tin phải bắn tới cả 10.000 máy → Server phải gửi `100 × 10.000 = 1.000.000 gói tin/giây` (cháy băng thông ngay!).
- **Giải pháp chia Kênh (`world_ch_1` .. `world_ch_10`):** Dùng SignalR `Groups` chia người chơi vào 10 kênh nhỏ kèm giới hạn **2 giây mới được chat 1 câu** (`ChatCooldown`). Lượng gói tin giảm đi hàng chục lần!

---

## Chương 5 (Stage 4B). Chịu Tải Lớn (Scale-Out): Khi 1 Máy Chủ Không Còn Đủ

Khi game đông người chơi, bạn không thể mua mãi 1 chiếc máy tính siêu đắt (Scale-Up), mà sẽ thuê **nhiều máy chủ nhỏ chạy song song** đằng sau một bộ chia tải (**Load Balancer**) — gọi là **Scale-Out**.

```mermaid
flowchart TB
    LB["⚖️ Load Balancer (Chia tải)"]
    LB --> S1["🖥️ Game Server #1\n(Stateless ASP.NET)"]
    LB --> S2["🖥️ Game Server #2\n(Stateless ASP.NET)"]
    S1 & S2 --> REDIS["⚡ Redis Cluster (Trên RAM)\n- Distributed Lock\n- Idempotency Cache\n- ZSET Leaderboard\n- SignalR Backplane"]
    S1 & S2 --> PG["🐘 PostgreSQL\n(Lưu trữ bền vững)"]
```

### Chuyện gì xảy ra nếu không có Redis khi chạy 2 Server?
1. **Hỏng khóa `InMemoryPlayerLockManager`**: Request 1 chui vào RAM của Server #1, Request 2 chui vào RAM của Server #2 → Hai máy không biết nhau đang khóa, lỗi nhân đôi tiền quay trở lại!
   - **Thuốc giải ([RedisPlayerLockManager.cs](../Infrastructure/Redis/RedisPlayerLockManager.cs)):** Cả 2 Server cùng xin khóa trên **Redis** bằng lệnh nguyên tử `SET lock:player:{id} {token} NX PX 10000` (có thời gian tự hủy 10 giây để lỡ Server #1 sập nguồn cũng không bị khóa chết tài khoản vĩnh viễn) và mở khóa an toàn bằng kịch bản Lua trên Redis.
2. **Hỏng Bảng Xếp Hạng khi có hàng triệu người chơi**: Đếm `COUNT(*) WHERE ArenaRating > myRating` trong SQL sẽ chậm dần khi bảng có triệu dòng.
   - **Thuốc giải ([IArenaLeaderboardStore.cs](../Modules/Arena/IArenaLeaderboardStore.cs) — `RedisArenaLeaderboardStore`)**: Cấu trúc **Sorted Set (`ZSET`)** của Redis luôn giữ điểm số đã sắp xếp sẵn trên RAM, lấy thứ hạng của bất kỳ ai trong 10 triệu người chỉ tốn `< 1 mili-giây` ($O(\log N)$)!
3. **Người ở Server #1 chat, người ở Server #2 không nghe thấy**:
   - **Thuốc giải ([Program.cs](../Program.cs))**: `AddStackExchangeRedis(...)` biến Redis thành **cầu nối (Backplane)** chuyển tiếp tin nhắn WebSocket giữa mọi máy chủ.

*(Khi bạn học trên máy cá nhân chưa bật Docker, [Program.cs](../Program.cs) thông minh tự động chuyển về chế độ SQLite + In-Memory để bạn bấm chạy `dotnet run` là lên ngay lập tức không cần cài đặt rườm rà!)*

---

## Chương 6 (Stage 5A). Kiến Trúc Gameplay Nâng Cao (Tinh Hoa từ ET & Edelstein)

Khi game lớn dần, code tính chỉ số và đánh trận rất dễ biến thành một rừng `if / else` không ai dám sửa. Stage 5A giải quyết triệt để bằng 3 thiết kế chuẩn công nghiệp:

### 6.1. Hệ thống Chỉ Số 5 Tầng (`NumericStatSheet` — học từ `egametang/ET`)
- **Nỗi đau cũ:** Tướng gốc `ATK = 100`, mặc nhẫn cộng `+40 ATK`, vào trận được Buff `+25% ATK` thành `175`. Nếu bạn sửa thẳng biến `Atk = 175`, đến lúc hết Buff làm sao trừ về cho đúng mà không bị sai số làm tròn?
- **Giải pháp ([Common/Numeric/NumericStatSheet.cs](../Common/Numeric/NumericStatSheet.cs) & [HeroStatCalculator.cs](../Modules/Hero/HeroStatCalculator.cs)):**
  - Mọi nguồn cộng/trừ đều được gắn nhãn **`SourceKey`** (ví dụ `"level_scaling"`, `"gear:nhẫn_lửa"`, `"buff:berserk"`) vào 5 tầng chuẩn RPG:
    $$Final = ((Base + Add) \times (1 + Pct) + FinalAdd) \times (1 + FinalPct)$$
  - Đơn vị phần trăm dùng **Basis Points** (`10_000 = 100%`, `2_500 = +25%`) bằng số nguyên `long` → tính toán chính xác tuyệt đối 100%.
  - Khi hết Buff `"buff:berserk"`, chỉ cần gọi `RemoveModifiersBySource("buff:berserk")` → bảng chỉ số tự tính lại từ các mảnh đang còn hiệu lực, quay về đúng con số ban đầu không sai 1 đơn vị!

### 6.2. Dây chuyền Sự Kiện `Pipeline<TMessage>` & Buff/Shield/Hồi Sinh (học từ `Kaioru/Edelstein`)
Mở [Common/Pipelines/Pipeline.cs](../Common/Pipelines/Pipeline.cs) và [Modules/Battle/Engine/CombatPipelines.cs](../Modules/Battle/Engine/CombatPipelines.cs):
- Thay vì trừ thẳng máu `target.Hp -= damage`, mỗi đòn đánh đi qua một **Dây Chuyền Lắp Ghép (`Pipeline`)** gồm các mắt xích (`IPipelinePlug`) xếp theo độ ưu tiên (`Priority`):

```mermaid
flowchart LR
    RAW["💥 Đòn đánh từ Lua\n(RawPower)"] --> P1["1. InvulnerabilityPlug\n(Đang Bất tử? -> Chặn đứng!)"]
    P1 --> P2["2. ArmorMitigationPlug\n(Trừ theo chỉ số Giáp động)"]
    P2 --> P3["3. ShieldAbsorptionPlug\n(Khiên Thánh hấp thụ trước)"]
    P3 --> P4["4. ApplyHpDamagePlug\n(Trừ vào máu thật)"]
    P4 --> DEATH{"Máu về 0?"}
    DEATH -- "Có Ấn Phượng Hoàng" --> REV["🐦‍🔥 BeforeDeath Pipeline\n(ReviveBuffPlug hồi sinh 35% HP!)"]
    DEATH -- "Còn sống / Đã xử lý" --> P5["5. ThornsReflectPlug\n(Giáp Gai phản đòn lại kẻ đánh)"]
```

- Tương tự, đầu mỗi lượt có dây chuyền **`BeforeTurn`** xử lý: nhảy máu độc/lửa (`Burn`), hồi máu theo lượt (`Regen`), và kiểm tra Choáng/Đóng Băng (`Stun` — gọi `ctx.Cancel("Stunned")` để bỏ qua lượt ra đòn!).
- Muốn thêm cơ chế mới (như Hút máu, Khiên phản phép, Bất tử 1 lượt), bạn chỉ cần viết thêm 1 `Plug` nhỏ cắm vào dây chuyền mà **không cần đụng vào động cơ chiến đấu chính**!

### 6.3. Biểu thức Điều Kiện Mở Khóa `ConditionEvaluator` (học từ `ET ConditionExpr`)
Mở [Common/Conditions/ConditionEvaluator.cs](../Common/Conditions/ConditionEvaluator.cs), [stages.json](../Data/MasterData/stages.json) và [shop_items.json](../Data/MasterData/shop_items.json):
- Thay vì viết cứng điều kiện mở khóa trong C#, người thiết kế game chỉ cần viết câu điều kiện tự nhiên ngay trong file JSON:
  - Mở ải 1-2: `"stage.cleared('stage_1_1')"`
  - Mở ải Trùm Rồng: `"player.level >= 2 && stage.cleared('stage_1_2')"`
  - Mua Nhẫn Lửa Bang Hội 5★: `"player.level >= 2 && guild.joined"`
- Ngay khi bật Server, `MasterDataStore` biên dịch các câu chữ đó thành **Cây Cú Pháp (`AST`)** lưu sẵn trên RAM (nếu viết sai chính tả trong JSON, Server báo lỗi ngay lúc khởi động để sửa liền!).

---

## Chương 7. Lộ Trình Tự Học 7 Buổi & Bài Tập Thực Hành Có Hướng Dẫn

### Cách khởi chạy dự án trên máy bạn
```bash
# 1. Chạy toàn bộ bộ kiểm thử tự động (23 bài test xanh mượt!)
dotnet test LearnBackend.sln

# 2. Chạy Game Server (mặc định dùng SQLite nên không cần cài thêm bất kỳ phần mềm nào)
dotnet run --project LearnBackend.csproj
```
Sau khi chạy `dotnet run`, mở trình duyệt vào địa chỉ hiện trên màn hình (ví dụ `http://localhost:5098`) để trải nghiệm ngay giao diện điều khiển Game trực quan, hoặc mở file [LearnBackend.http](../LearnBackend.http) trong VS Code / Rider để bấm gửi từng gói tin API và xem kết quả JSON trả về!

---

### 7 Bài Tập Nhỏ "Học Đi Đôi Với Hành" (Từ Dễ Đến Vừa)

1. **Bài tập 1 (Làm quen Master Data — 10 phút):**
   - Mở [Data/MasterData/game_rules.json](../Data/MasterData/game_rules.json), đổi `"starterGold"` từ `1000` thành `5000`. Khởi động lại server, đăng ký 1 tài khoản mới và mở Sổ Cái (`GET /api/player/ledger`) xem dòng `"StarterBonus"` đã ghi nhận `5000` Vàng như thế nào.
2. **Bài tập 2 (Thử tài viết Kỹ năng Lua — 20 phút):**
   - Tạo file mới `Data/Scripts/Skills/skill_thunder_strike.lua`: đánh `135% ATK` và có `40%` tỉ lệ gây Choáng (`ctx:add_status(target, "stun", 0, 1, "thunder_stun", "Giật Điện Choáng")`).
   - Gắn `"skill_thunder_strike"` vào mảng `"skillIds"` của tướng `hero_kael` trong [heroes.json](../Data/MasterData/heroes.json), cho Kael vào đội hình đánh thử và xem dòng `[Control]` hiện lên trong Nhật ký chiến đấu!
3. **Bài tập 3 (Cấu hình Điều kiện Mở khóa không cần code C# — 15 phút):**
   - Mở [Data/MasterData/shop_items.json](../Data/MasterData/shop_items.json), thêm 1 gói hàng mới yêu cầu `"unlockCondition": "hero.maxLevel >= 3 || player.arenaRating >= 1020"`. Vào tab Cửa Hàng xem trạng thái khóa, sau đó nâng cấp 1 Hero lên Lv.3 để thấy gói hàng tự động mở khóa!
4. **Bài tập 4 (Kiểm chứng chống trừ tiền đúp `Idempotency` — 15 phút):**
   - Mở [LearnBackend.http](../LearnBackend.http) mục số `9` (`POST /api/player/stamina/refill` có sẵn header `X-Idempotency-Key: refill-demo-key-001`). Bấm gửi **2 lần liên tiếp** và quan sát: lần thứ 2 trả về header `X-Idempotency-Replayed: true` và số Kim Cương của bạn **chỉ bị trừ đúng 1 lần**!
5. **Bài tập 5 (Đọc và viết Unit Test — 25 phút):**
   - Mở [LearnBackend.Tests/NumericStatSheetTests.cs](../LearnBackend.Tests/NumericStatSheetTests.cs) và [CombatPipelineAndBuffTests.cs](../LearnBackend.Tests/CombatPipelineAndBuffTests.cs). Viết thêm 1 hàm `[Fact]` kiểm tra hiệu ứng `Invulnerable` (Bất tử) chặn 100% sát thương của Trùm Rồng về `0`, rồi chạy `dotnet test`.
6. **Bài tập 6 (Thêm Plug mới vào `CombatPipelines` — 35 phút):**
   - Mở [Modules/Battle/Engine/CombatPipelines.cs](../Modules/Battle/Engine/CombatPipelines.cs), thử viết thêm một `CriticalArmorBreakPlug` hoặc cơ chế Hút Máu (`Lifesteal` ở tầng `PostProcess`: hồi lại 15% `FinalHpDamage` cho người đánh) để cảm nhận sức mạnh của kiến trúc `Pipeline`!
7. **Bài tập 7 (Trải nghiệm Hạ tầng Production với Docker — 30 phút):**
   - Bật cụm PostgreSQL + Redis bằng lệnh `docker compose up -d` (xem [docker-compose.yml](../docker-compose.yml)), cấu hình chuỗi kết nối Redis và PostgreSQL trong `appsettings.Development.json` để thấy dòng log khởi động chuyển sang chế độ **`Redis Distributed (Lock + Idempotency + ZSET + SignalR Backplane)`**.

---

## Phụ Lục. Từ Điển Thuật Ngữ Backend Bỏ Túi

| Thuật ngữ | Giải thích ngắn gọn cho người mới |
|---|---|
| **API / Endpoint** | "Cổng giao tiếp" trên Server (ví dụ `POST /api/shop/buy`) để Client gửi yêu cầu lên và nhận dữ liệu về. |
| **DTO (Data Transfer Object)** | Khuôn dữ liệu gọn nhẹ chỉ dùng để đóng gói thông tin gửi qua mạng giữa Client và Server. |
| **Entity & EF Core (ORM)** | `Entity` là class C# đại diện cho 1 bảng trong Database; `EF Core` là thư viện dịch code C# (`db.Players.Where(...)`) sang câu lệnh SQL tự động. |
| **DI (Dependency Injection)** | Cơ chế lắp ghép tự động của .NET (cấu hình trong `Program.cs`): khi `BattleService` cần `GameDbContext` và `MasterDataStore`, .NET tự động tiêm (inject) vào hàm khởi tạo thay vì bạn phải `new` thủ công khắp nơi. |
| **Singleton vs Scoped** | `Singleton`: Tạo **1 bản duy nhất** sống suốt đời Server (dùng cho `MasterDataStore`, `LuaSkillRunner`). `Scoped`: Tạo **mới cho mỗi HTTP request** rồi hủy khi trả lời xong (dùng cho `GameDbContext`, các `*Service`). |
| **ACID Transaction** | Cam kết "Được ăn cả, ngã về không" khi lưu Database: mọi bước bên trong Transaction phải cùng thành công, nếu 1 bước lỗi thì hoàn tác sạch sẽ. |
| **Race Condition** | Lỗi xảy ra khi 2 luồng xử lý chạy đua đọc/ghi chung 1 dữ liệu cùng lúc dẫn đến sai lệch số dư. |
| **Pessimistic vs Optimistic Lock** | **Khóa Bi Quan (`PlayerLock`)**: Cửa khóa trước rồi mới cho vào làm từng người một. **Khóa Lạc Quan (`BossVersion`)**: Cứ cho mọi người cùng tính toán, lúc lưu ai chậm chân thấy dữ liệu đã đổi phiên bản thì tự tính lại. |
| **Idempotency (Tính lũy đẳng)** | Tính chất đảm bảo gửi cùng 1 yêu cầu 1 lần hay 10 lần liên tiếp thì tác động lên tài khoản (trừ tiền, cộng đồ) vẫn chỉ xảy ra đúng 1 lần duy nhất. |
| **Stateless Server** | Máy chủ không giữ khư khư dữ liệu riêng của người chơi trong RAM cục bộ giữa các request, nhờ đó dễ dàng nhân bản ra 5–10 máy chủ chạy song song. |
