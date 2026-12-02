# Tải game và hướng dẫn sử dụng

[← Về trang giới thiệu](../README.md)

## 1. Tải về

**[⬇ Tải WordOrbit_Windows.zip](https://github.com/knight3007/MULTIMEDIA---PROJECT-1/raw/main/release/WordOrbit_Windows.zip)** (khoảng 87 MB). File nằm ở thư mục [`release/`](../release/) của repo.

**Yêu cầu máy**

- Windows 10 hoặc 11, 64-bit
- Khoảng 300 MB ổ đĩa trống
- Bàn phím; loa hoặc tai nghe để nghe phát âm
- Để gõ tiếng Việt có dấu: bộ gõ như Unikey hoặc bộ gõ tiếng Việt của Windows

## 2. Cài đặt

1. Giải nén `WordOrbit_Windows.zip` vào một thư mục bất kỳ, ví dụ `D:\Games`. Sẽ có thư mục `WordOrbit`.
2. Mở `WordOrbit\WordOrbit.exe`.
3. Nếu Windows hiện "Windows protected your PC", chọn **More info → Run anyway**. Game chưa được ký số nên Windows cảnh báo lần đầu.

Không cần cài thêm gì để học và chơi. Lần đầu mở Thư viện, game tự giải nén **2 bộ từ cơ bản** có sẵn (41 từ: đồ vật, thiên nhiên, cảm xúc, tính chất, con vật, hoạt động), nên có thể học ngay. Bản phát hành công khai không kèm hình minh họa vì chưa rõ bản quyền; các từ vẫn có nghĩa và phát âm đầy đủ.

Muốn gỡ thì xóa thư mục đã giải nén.

## 3. Học từ vựng

1. Ở màn hình chính, chọn **Bắt đầu học** để mở **Thư viện từ vựng**.
2. Chọn một bộ từ (mỗi bộ là một hành tinh trên bản đồ sao), rồi chọn **Học flashcard**.
3. Xem từng thẻ: từ tiếng Anh, tiếng Nhật, nghĩa tiếng Việt, hình minh họa và phát âm. Từ chưa có hình vẫn hiển thị bình thường với dòng "Chưa có ảnh cho từ này".

## 4. Chơi Meteor Defense

1. Trong Thư viện, chọn bộ từ rồi nhấn **▶ Chơi ngay**.
2. Ở màn **Cấu hình ván chơi**, chọn ngôn ngữ học (Anh → Việt hoặc Nhật → Việt), độ khó, gợi ý chữ, cách trả lời và cách nhắm mục tiêu, rồi nhấn **▶ Bắt đầu**.
3. Mỗi thiên thạch mang một từ. Gõ đáp án rồi nhấn **Enter**. Mỗi ký tự đúng bắn một tia laser; gõ xong từ thì thiên thạch nổ.
4. Đừng để thiên thạch chạm phòng tuyến, mỗi lần chạm sẽ mất máu.

**Phím tắt**

| Phím | Tác dụng |
|---|---|
| Enter | Gửi đáp án |
| Tab | Chọn hoặc đổi mục tiêu (khi chế độ nhắm cho phép) |
| Esc | Tạm dừng |
| F2 | Giảm chuyển động |

Hết ván, màn kết quả cho biết số từ đúng, từ bỏ lỡ, lần Enter sai, lỗi gõ, và cho mở lại thẻ của những từ cần ôn.

## 5. Thêm bộ từ có sẵn

Nếu được gửi một bộ từ (thư mục có file `content_pack.json`), chép cả thư mục đó vào:

```
%USERPROFILE%\AppData\LocalLow\MultimediaProject1\Word Orbit G-003 Prototype\ContentPacks\
```

Mở lại Thư viện, bộ từ mới sẽ xuất hiện. Trong Thư viện cũng có dòng ghi đường dẫn thư mục này.

## 6. Tự tạo bộ từ từ Excel (dành cho người soạn nội dung)

Phần này cần chạy mô hình AI trên máy, nặng hơn nhiều so với chơi game.

**Yêu cầu thêm**

- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- Bản sao của repo này (`git clone https://github.com/knight3007/MULTIMEDIA---PROJECT-1.git`)
- Khoảng 15 GB ổ đĩa cho image Docker và mô hình AI
- Kết nối Internet để tìm ảnh và tạo phát âm
- GPU NVIDIA là không bắt buộc, nhưng giúp chạy nhanh hơn

**File Excel**

Một sheet tên `Vocabulary` với dòng tiêu đề:

| english | japanese | vietnamese | target_sense |
|---|---|---|---|
| umbrella | 傘 | cái ô | |
| bat | コウモリ | con dơi | the flying mammal |

`target_sense` không bắt buộc. Điền khi từ có nhiều nghĩa, để AI tìm đúng nghĩa cần học.

**Các bước**

1. Mở Docker Desktop.
2. Trong thư mục repo, build image một lần:

   ```powershell
   docker compose build pipeline
   ```

3. Chọn nơi lưu mô hình AI (khoảng 8 GB):

   - **Mặc định (khuyên dùng):** không cần làm gì. Mô hình nằm trong volume Docker `wo_hf`, nạp nhanh nhất. Volume này nằm trên ổ chứa dữ liệu Docker; muốn đổi ổ thì vào Docker Desktop → *Settings → Resources → Advanced → Disk image location*.
   - **Một thư mục bạn chọn**, ví dụ `D:\WordOrbitModels`: tạo thư mục đó, chép `.env.example` thành `.env` (cùng chỗ với `compose.yaml`), rồi bỏ dấu `#` ở 2 dòng và sửa đường dẫn, dùng dấu `/`:

     ```
     MODEL_CACHE_TYPE=bind
     MODEL_CACHE_DIR=D:/WordOrbitModels
     ```

     Từ đó mọi lệnh Docker và cả game đều dùng thư mục này. Nạp mô hình từ thư mục Windows chậm hơn khoảng 3 lần so với mặc định. Nếu đã tải mô hình vào `wo_hf` trước đó, có thể chép sang thay vì tải lại:

     ```powershell
     docker run --rm --entrypoint sh -v wo_hf:/from -v D:/WordOrbitModels:/to multimedia-project-1:local -c "cp -a /from/. /to/"
     ```

4. Tải trước 2 mô hình AI (Qwen3-1.7B và SigLIP2) vào nơi đã chọn. Chỉ cần làm một lần; các lần sau dùng lại bản đã tải. Nếu bỏ qua bước này, lần nhập Excel đầu tiên sẽ tự tải nhưng phải chờ rất lâu ở bước đầu.

   ```powershell
   docker compose run --rm --entrypoint python pipeline -c "from huggingface_hub import snapshot_download as d; [print(d(m)) for m in ('Qwen/Qwen3-1.7B', 'google/siglip2-so400m-patch16-384')]"
   ```

   Lệnh in ra 2 đường dẫn `/root/.cache/huggingface/hub/...` là đã tải xong.

5. Mở game **từ trong thư mục repo**, chọn **Nhập từ Excel** ở màn hình chính (hoặc **+ Nhập từ Excel** trong Thư viện), rồi chọn file Excel.
6. Màn tác vụ hiển thị từng bước xử lý. Khi đủ 5 từ đầu tiên, nút **Học EN–VI** / **Học JA–VI** cho phép học ngay trong lúc hệ thống làm tiếp phần còn lại.
7. Xong việc, bộ từ mới xuất hiện trong Thư viện.

Thời gian tham khảo: khoảng 4–6 phút cho 20 từ trên máy có GPU GTX 1650. Chạy không dùng game, xem [Docker pipeline](DOCKER_PIPELINE.md).

## 7. Gặp lỗi

| Hiện tượng | Cách xử lý |
|---|---|
| Thư viện không có 2 bộ từ cơ bản | Kiểm tra thư mục `WordOrbit_Data\StreamingAssets\StarterPacks` còn đủ 2 file zip. Nếu đã tự xóa bộ từ, xóa file `.starter_starter_1` / `.starter_starter_2` trong thư mục ở mục 5 rồi mở lại Thư viện |
| Không nghe tiếng | Kiểm tra loa và âm lượng của Windows |
| Không gõ được tiếng Việt có dấu | Bật Unikey hoặc bộ gõ tiếng Việt |
| Nhập Excel báo chưa có Docker | Mở Docker Desktop, chạy `docker compose build pipeline`, mở game từ thư mục repo |
| File Excel bị từ chối | Kiểm tra tên sheet `Vocabulary` và các cột tiêu đề như bảng ở mục 6 |
