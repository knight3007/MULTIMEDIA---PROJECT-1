# Word Orbit

**Học từ vựng tiếng Anh và tiếng Nhật qua thẻ từ và một trò chơi gõ chữ ngoài không gian.**

Word Orbit là đồ án môn Multimedia, phi thương mại. Người học mở một bộ từ, xem từng thẻ (từ, nghĩa tiếng Việt, hình minh họa, phát âm), rồi luyện ngay trong trò chơi **Meteor Defense**: gõ đúng nghĩa để bắn hạ thiên thạch trước khi chúng chạm phòng tuyến.

👉 **[Tải game và hướng dẫn sử dụng](docs/DOWNLOAD_AND_HOW_TO_USE.md)**

---

## Có gì trong game

- **Có sẵn 2 bộ từ cơ bản** (41 từ) ngay khi tải về, không cần cài thêm gì.
- **Thư viện từ vựng.** Mỗi từ là một thẻ gồm tiếng Anh, tiếng Nhật, nghĩa tiếng Việt, hình minh họa và phát âm EN/JA. Từ chưa có hình vẫn được học bình thường; thẻ ghi rõ "Chưa có ảnh cho từ này".
- **Meteor Defense.** Mỗi thiên thạch mang một từ. Gõ đáp án để bắn, mỗi ký tự đúng là một phát laser. Có nhiều đợt tấn công, combo, điểm số, vật phẩm hỗ trợ và tàu UFO.
- **Hai chế độ ngôn ngữ.** Anh → Việt và Nhật → Việt, dùng chung một bộ từ.
- **Tùy chỉnh ván chơi.** Chọn độ khó, kiểu gợi ý chữ, cách trả lời và cách nhắm mục tiêu (tự nhắm hoặc dùng phím Tab).
- **Ôn tập sau ván.** Màn kết quả cho biết từ đúng, từ bỏ lỡ, lỗi gõ, và mở lại thẻ của những từ cần ôn. Lịch sử học được lưu trên máy.
- **Tự tạo bộ từ từ Excel** (dành cho người soạn nội dung). Nhập một file Excel, hệ thống AI tự tìm hình và tạo phát âm. Có thể bắt đầu học khi mới xong 5 từ đầu tiên.

## Cách hệ thống tạo bộ từ

```
Excel (english, japanese, vietnamese)
   → Qwen3-1.7B viết câu tìm ảnh cho từng từ (từ khó dùng bảng câu tìm đã kiểm chứng)
   → tìm ảnh trên DuckDuckGo
   → SigLIP2 chấm điểm, chọn ảnh khớp nghĩa nhất
   → gTTS tạo phát âm tiếng Anh và tiếng Nhật
   → Content Pack (JSON + media, có kiểm tra hash) → game đọc và chơi
```

Toàn bộ chạy trong Docker trên máy người dùng, có dùng GPU nếu máy có.

## Công nghệ

| Phần | Công nghệ |
|---|---|
| Game | Unity 6 (6000.6), 2D, Windows desktop, TextMesh Pro, font Noto Sans / Noto Sans JP |
| Tạo nội dung | Python, Docker Compose, Qwen3-1.7B, SigLIP2 (so400m-patch16-384), DuckDuckGo search, gTTS |
| Dữ liệu | Content Pack v1 ([hợp đồng dữ liệu](docs/contracts/content_pack_v1.md)) |
| Kiểm thử | Python `unittest`, Unity EditMode và PlayMode tests |

## Cấu trúc thư mục

| Thư mục | Nội dung |
|---|---|
| `game/New Unity Project/` | Mã nguồn game Unity |
| `collect data script/` | Pipeline Python: nhập Excel, tìm ảnh, tạo audio, đóng gói Content Pack |
| `Dockerfile`, `compose.yaml` | Đóng gói pipeline để chạy trong Docker |
| `docs/` | Tài liệu: [thiết kế game](docs/game/GDD_v0.1.md), [hợp đồng dữ liệu](docs/contracts/), [pipeline Docker](docs/DOCKER_PIPELINE.md) |
| `data/vocabulary/` | Bộ 100 từ dùng để đánh giá pipeline |
| `tests/fixtures/` | Dữ liệu mẫu cho kiểm thử |

## Về hình ảnh và bản quyền

Hình minh họa do pipeline tìm từ Internet và chỉ dùng cho mục đích học tập trong đồ án. Repo này không phát tán lại các hình đó. Phát âm được tạo bằng gTTS.

## Tác giả

[knight3007](https://github.com/knight3007), đồ án môn Multimedia, 2026.
