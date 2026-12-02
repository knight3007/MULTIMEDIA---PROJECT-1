# OPT-001 round-2 deep-research report (GPT, pasted by owner 2026-12-01)

> Source: ChatGPT Deep Research answer to `DOCKER_MODEL_DEEP_RESEARCH_PROMPT_v0.2.md`. Kept verbatim as input data. Versions, dates, sizes, licences and all timings in it are the report's own claims or estimates and are **not verified** by the project. See `OPT001_PLAN_v0.2.md` for what the project accepts.

---

Word Orbit vòng hai: thiết kế để đạt dưới hai phút mà không hạ chất lượng
Tài liệu vòng hai đặt mục tiêu cao hơn đáng kể so với vòng một: trên Tier A phải đưa “Học ngay” xuống ≤45 s, 20 từ xuống ≤120 s và 100 từ xuống ≤6 phút, đồng thời giữ nguyên gate chất lượng good ≥ 52, bad ≤ 2, không phát sinh từ bad mới; Tier B–D phải dùng cùng tiêu chuẩn chất lượng thay vì tự động đổi sang model yếu hơn để chạy nhanh. 
 Kết luận của nghiên cứu này là mục tiêu 45 s / 120 s có thể khả thi nhưng không thể bảo đảm cho 20 từ hoàn toàn mới với live web search chỉ bằng tối ưu inference. Con đường thực tế nhất là biến pipeline thành hai đường: fast path gần như xác định cho cache/precomputed knowledge/verified assets và slow path cho từ chưa từng gặp. Với Tier A, thiết kế tốt nhất có thể nhắm T5 ≈ 32–45 s và T20 ≈ 82–115 s khi runtime đã cài sẵn, model warm hoặc cold nhẹ, mạng bình thường và khoảng 60–80% từ đi qua fast path; T100 ≈ 290–355 s — tất cả là ước lượng cần benchmark. Với 20 từ hoàn toàn mới, chưa cache và phải live search, mức hợp lý hơn là T5 ≈ 45–70 s, T20 ≈ 125–190 s, vì search/download là thành phần có độ trễ ngoài quyền kiểm soát và ddgs không công bố SLA/rate-limit cố định. ddgs 9.16.1 hiện là bản PyPI mới nhất tôi xác minh được, và bản thân thư viện là metasearch aggregator chứ không phải API có latency SLA. 
 Vì vậy, cách duy nhất để mục tiêu dưới hai phút trở nên ổn định là giảm tỷ lệ từ phải đi vào mạng, không chỉ làm Qwen/SigLIP nhanh hơn.

Thiết kế đích và ma trận phần cứng
Round một đã đúng khi chuyển Qwen3-1.7B sang GGUF và giữ SigLIP2, nhưng vòng hai nên đi xa hơn: bỏ LLM khỏi critical path của phần lớn từ, thay bằng lookup theo sense, chỉ gọi model cho trường hợp không phủ được; đồng thời giữ nguyên google/siglip2-so400m-patch16-384 cho quyết định cuối cùng cho đến khi một ranker nhỏ hơn chứng minh được top-1 agreement trên 78 từ. Qwen3-1.7B có 1.7B tham số, 28 layer và context 32,768; bản GGUF Q4_K_M khoảng 1.28 GB, so với 4.07 GB F16. 
 google/siglip2-so400m-patch16-384 có checkpoint khoảng 4.54 GB ở precision phát hành, còn google/siglip2-base-patch16-224 khoảng 1.5 GB; cả hai model card hiện ghi Apache-2.0. 
 SigLIP 2 được công bố ở bốn quy mô, từ ViT-B 86M đến So400m 400M và 1B, và paper báo cáo model mới tốt hơn SigLIP trước đó ở zero-shot classification/retrieval; điều này không chứng minh base-224 giữ nguyên top-1 của Word Orbit, nên không được tự động đổi ranker trên máy yếu. 

Tier	Chạy local	Backend đề xuất	Thời gian ước lượng	Optional AI download / disk	Peak RAM ước lượng	Fallback an toàn
A — 16 GB + GTX 1650 4 GB	lookup/query table, fallback Qwen, search, rank, TTS, validate	Native Windows llama.cpp CUDA; SigLIP PyTorch/ORT CUDA; CPU cho text embedding nếu đã cache	Fast-path mix: T5 32–45 s, T20 82–115 s; 100 từ 290–355 s. 100% unseen/live: T5 45–70 s, T20 125–190 s. Ước lượng	Qwen Q4_K_M 1.28 GB; full SigLIP2 checkpoint 4.54 GB trước tối ưu; runtime/voice/index cộng thêm. 
~7–11 GB host, ước lượng; VRAM phải đo riêng vì weights, activations, CUDA context và desktop display cùng tranh 4 GB	Nếu CUDA allocation fail → giảm batch, giữ cùng model; sau đó CPU; không đổi pick/model nếu chưa vượt gate
B — 16 GB + iGPU/MX 2 GB	lookup, Qwen nhỏ/fallback, search; rank local nếu backend pass validation	Intel: OpenVINO GPU/CPU; generic Windows GPU: ORT DirectML; NVIDIA MX: CUDA nếu đủ VRAM; llama.cpp Vulkan/CPU	T5 55–90 s, T20 180–285 s, ước lượng	Qwen3-0.6B Q4_K_M 484 MB chỉ được dùng sau agreement test; ORT Windows wheel bản 1.32.0 khoảng 16.7 MB cho CPython 3.13 x64, chưa gồm model. 
~7–12 GB, ước lượng	Nếu ranker không giữ gate → teacher/prebuilt pack, không dùng ranker yếu hơn
C — 8 GB iGPU, HDD/slow SSD	lookup/index, validation, import; local generation chỉ khi memory probe đạt	llama.cpp CPU AVX2/Vulkan; OpenVINO trên Intel; ORT DirectML khi provider test pass	Local fresh T5 90–180 s, T20 5–10 min, ước lượng; prebuilt import thường vài giây đến vài chục giây tùy kích thước/ổ đĩa, phải benchmark	Nên chỉ tải Qwen nhỏ/index khi cần; không bundle 4.54 GB SigLIP mặc định	~5.5–7.5 GB, ước lượng	Không đủ RAM → disable generation, giữ import/play
D — 4–8 GB, 2 cores, không virtualization	import, hash, validate, play	Không Docker; native pack reader/validator	Không local generation; import timing phải đo	base game + pack only	phụ thuộc Unity/pack; AI = 0	Teacher-built pack hoặc explicit missing

Docker Desktop không còn hợp lý làm runtime bắt buộc cho B/C/D. Docker hiện yêu cầu 8 GB system RAM trên Windows, WSL2/virtualization phải hoạt động; GPU passthrough của Docker Desktop trên Windows đi qua WSL2 và hỗ trợ NVIDIA GPU-PV. 
 Tier C vì vậy ở đúng ngưỡng tối thiểu Docker trước khi Unity và models sử dụng RAM; Tier D có thể không chạy Docker nếu virtualization không có. Một native Windows worker giảm một lớp VM và phù hợp hơn: llama.cpp hỗ trợ CUDA, Vulkan, SYCL/OpenVINO và có --list-devices; build có thể chứa nhiều backend động bằng GGML_BACKEND_DL. 
 OpenVINO hỗ trợ Intel HD/UHD/Iris/Iris Xe trên Windows 10/11, còn ORT DirectML yêu cầu DirectX 12 và hỗ trợ NVIDIA Kepler+, AMD GCN+, Intel Haswell iGPU+. 

Probe khi khởi động nên thu thập tổng/available RAM, dedicated/shared VRAM, vendor/device ID, CPU flags gồm AVX2, free disk, Docker/WSL availability, sau đó thử thực tế execution provider bằng model/call nhỏ; thông tin “GPU có mặt” không đủ để suy ra inference sẽ load được. Với llama.cpp, dùng --list-devices; với ORT gọi get_available_providers() rồi thực hiện một inference smoke-test; với OpenVINO dùng Core().available_devices. Nếu load thất bại/OOM: giải phóng model khác → giảm batch/candidate concurrency → chuyển cùng model sang CPU → nếu vẫn thất bại thì chuyển sang prebuilt/teacher pack hoặc missing. Không có bước nào được phép đổi model/ranker sang phương án chưa pass gate chỉ vì máy yếu.

Những thay đổi đáng làm nhất
Bảng dưới đây xếp hạng theo giây tiết kiệm trên 20 từ / giờ phát triển, nhưng các con số là marginal estimates, không cộng thẳng với nhau vì nhiều ý tưởng cùng loại bỏ một phần critical path.

Ý tưởng	Tiết kiệm 20 từ	Ảnh hưởng T5	Output	Bằng chứng accuracy cần có	Tier	Effort	Licence	Nguồn
Sense-aware precomputed query table + verified asset cache	70–170 s, ước lượng theo cache hit	lớn nhất	near-exact nếu key gồm word+meaning+sense	Cache verified = exact; query table mới phải đối chiếu 78/78, relabel mọi khác biệt	A–D	12–24 h, ước lượng	WordNet licence; JMdict licence riêng	WordNet cho phép copy/modify/distribute với notice; JMdict cho phép bundling nhưng yêu cầu acknowledgment và cơ chế update. 
Streaming DAG thay batch barrier	45–90 s, ước lượng	rất lớn	no	cùng inputs/candidates phải cho cùng output/hash	A–C	12–20 h	code project	scheduling-only
Search/download overlap + thumbnail-first + pooled HTTP	25–70 s, ước lượng	lớn	near-exact	thumbnail-first phải đo top-1 agreement và false-reject; ≥77/78 agreement chỉ là screening gate, mọi changed pick phải relabel	A–C	10–18 h	phụ thuộc source assets	ddgs không cung cấp SLA/rate-limit contract; không thiết kế dựa trên “N qps” giả định. 
Lookup/rules trước Qwen	10–35 s, ước lượng	vừa	yes ở query/route	78/78 route/query comparison + learning curve dataset mới	A–C	16–30 h	WordNet/JMdict/OMW per-resource	WordNet mô hình hóa POS/senses; OMW yêu cầu kiểm licence từng wordnet. 
Giảm output Qwen thành enum + short query	5–20 s, ước lượng	vừa	near-exact	compare route/query string semantics; all 78 recheck	A–C	4–8 h	Apache-2.0 Qwen3	Qwen3-1.7B Apache-2.0. 
Native Windows runtime thay Docker cho end user	startup 5–100+ s trong case RAM-pressure, ước lượng	chủ yếu cold start	no	byte-identical pack	A–D	20–40 h	llama.cpp MIT; ORT MIT; bundle dependencies separately	Docker WSL2 giữ Linux VM; WSL memory reclaim tồn tại chính để trả unused memory về host. 
Batch toàn bộ SigLIP candidates + cached text embeddings	10–35 s, ước lượng	vừa	no nếu preprocessing/precision giữ nguyên	exact candidate set/top-1 comparison	A–B	8–16 h	Apache-2.0 model	HF docs hỗ trợ get_text_features; preprocessing chuẩn lower-case, max length 64. 
SigLIP2-base-224 hoặc so400m-224	15–50 s, ước lượng	vừa	yes	phải 78/78 full re-score; target ≥77/78 top-1 agreement và good≥52, bad≤2, no-new-bad	A–C	12–24 h	Apache-2.0	Base = 86M theo paper, nhưng không có benchmark GTX1650 trực tiếp tìm được. 
Offline TTS / cached audio	5–30 s, ước lượng	nhỏ-vừa	yes ở audio waveform	native-speaker JA reading/accent QA	A–C	16–40 h	model-specific	MeloTTS hỗ trợ EN/JA và repo nói CPU real-time, MIT; chưa có benchmark i5-10300H trực tiếp. 

Điểm quan trọng nhất là cache coverage có thể được lượng hóa. Nếu một 20-word unseen job của pipeline tối ưu vẫn mất ước lượng 150 s, còn fast path mất 70 s, để đạt 120 s cần coverage tối thiểu xấp xỉ (150−120)/(150−70)=37.5%; nếu unseen job thực tế là 180 s, coverage cần khoảng 55%. Đây chỉ là công thức break-even, không phải benchmark. Vì vậy nên log exact_asset_hit, sense_query_hit, index_candidate_hit riêng; một “cache hit rate” gộp chung sẽ che mất bước nào thực sự tiết kiệm thời gian.

Precomputed data có thể tạo mức coverage này mà không cần model nhỏ hơn. WordNet hữu ích cho English POS/sense; JMdict cho Japanese dictionary data, nhưng JMdict yêu cầu application có quy trình cập nhật dữ liệu định kỳ. 
 Open Multilingual WordNet cảnh báo mỗi component có licence riêng dù các wordnet trong package cho phép redistribution. 
 Với ảnh, Wikimedia Commons cho phép reuse rộng rãi nhưng licence/attribution khác nhau theo từng file và chính Wikimedia yêu cầu reuser tự verify copyright status. 
 Openverse chỉ aggregate metadata và yêu cầu tuân thủ licence của từng asset; Openverse cũng nói rõ họ không bảo đảm trạng thái licence. 
 Open Images ghi annotations là CC BY 4.0 và ảnh được liệt kê CC BY 2.0, nhưng Google cũng yêu cầu tự verify licence mỗi ảnh. 
 Vì vậy, ship index metadata dễ quản trị hơn bundle pixels: lưu asset_id, URL/source, licence string/version, creator, attribution, perceptual hash và precomputed score; chỉ bundle ảnh đã qua licence audit.

Nếu giả định thumbnail WebP/JPEG 40–80 KB/ảnh và 3 candidates × 10,000 senses, index pixels sẽ khoảng 1.2–2.4 GB; đây là ước lượng từ công thức 10,000 × 3 × 40–80 KB, không phải kích thước dataset đã đo. Chỉ metadata + embeddings sẽ nhỏ hơn nhiều; ví dụ vector 768-d FP16 là khoảng 1.5 KB/vector, nên 30,000 vectors ≈ 45 MB trước index overhead — cũng là phép tính thiết kế, chưa phải benchmark. Với repo đại học công khai, nên ship metadata/index và tải/bundle chỉ những asset có provenance/license manifest rõ ràng.

Critical path và ngân sách thời gian
Không thể suy ra chính xác 366 s hiện tại từ tổng thời gian. Dưới đây là một giả thuyết profiling, không phải đo đạc. Dữ liệu người dùng chỉ chứng minh T5=264 s, T20=366 s và model-load dao động 3–117 s; mọi chia nhỏ bên dưới phải được xác nhận bằng một run instrumented.

Stage hiện tại	Ước lượng đóng góp / 20 từ	Vì sao có thể lớn
Runtime + model load	20–120 s	dữ liệu dự án đã thấy 3–117 s; WSL page cache/RAM pressure có thể ảnh hưởng nhưng chưa chứng minh causality
Qwen 20 words	20–55 s	serial generation + prompt/tokenization; cần log prompt_tokens/output_tokens/tok/s
Search + downloads	80–150 s elapsed	network tail latency, 4 parallel downloads, serial/batch barriers
SigLIP ranking	30–75 s	400M vision encoder, 384 px; candidate preprocessing + GPU batches nhỏ
gTTS	15–45 s elapsed	network request per clip; library dùng undocumented Google Translate speech endpoint
hash/validate/write	3–12 s	disk + serialization

gTTS tự mô tả là interface tới Google Translate TTS và cảnh báo upstream có thể thay đổi không báo trước vì đây là chức năng undocumented, nên không nên coi đây là dependency có SLA. 

Best-design budget cho Tier A, warm hoặc mild-cold, ~70% fast-path coverage — tất cả là ước lượng:

Stage	T5	T20	T100
Native worker + mmap/model init	3–8 s	3–8 s	3–8 s
Sense lookup / fallback routing	1–4 s	3–10 s	15–45 s
Search/download misses, overlapped	12–24 s	35–60 s	180–250 s
SigLIP batches	7–14 s	18–30 s	70–110 s
Audio/cache, fully overlapped where possible	4–10 s	10–25 s	45–90 s
validate/atomic append	1–3 s	3–8 s	15–30 s
Critical-path total	32–45 s	82–115 s	290–355 s

Các hàng không cộng số học đơn giản vì search, ranking và audio chạy overlap. Timeline 20 từ nên trông như sau:

text
Copy
0s        10        20        30        40        50        60        80       100      115
|---------|---------|---------|---------|---------|---------|---------|--------|--------|
init      ████
lookup    ███████
search W1-5    ███████████
download W1-5    █████████
rank W1-5             ███████
audio W1-5        ███████
validate W1-5                 ███        -> "Học ngay" ~32-45 s

search W6-20       ███████████████████████████
download W6-20       ████████████████████████
rank W6-20                    █████████████████████
audio W6-20          ███████████████████
validate/append                  ███ ███ ███ ███ ███ -> complete ~82-115 s
Mấu chốt là không có batch barrier giữa các stage. Mỗi word là một DAG item với bounded queues:

resolve-sense → route/query → search → download → prefilter → rank → audio → atomic validate/append.

Một word chỉ chuyển sang ready khi ảnh + cả audio EN/JA + validation đều xong; text-only preview có thể có trạng thái khác nhưng không được âm thầm tính là “ready”. Lý do pedagogical để giữ media đầy đủ là khá mạnh: multimedia-learning literature nhìn chung cho thấy words+images tốt hơn words alone, và một meta-analysis L2 gần đây cũng cho thấy lợi ích của kết hợp L1 với pictures. 
 Tuy nhiên ảnh/audio không nên chặn UI import/preview; chỉ chặn trạng thái fully_ready.

Profiling một run nên ghi timestamps monotonic cho queue_enter, queue_leave, stage_start, stage_end, bytes downloaded, candidate count, token count, GPU batch size, cache hit kind và validation end. Song song chạy py-spy record, PyTorch profiler quanh SigLIP, nvidia-smi dmon cho GPU/memory/utilization, và Windows/WSL RSS/commit counters. Kết quả cần có cả sum(stage CPU/GPU time) lẫn critical-path elapsed, vì cộng stage time sẽ double-count overlap. Một trace Chrome/Perfetto từ các span là cách trực quan nhất để chứng minh T5/T20 bị chặn ở đâu.

Ba thay đổi ưu tiên và cách triển khai
Fast path theo sense, không theo chuỗi từ
Đây là thay đổi có ROI cao nhất vì loại khỏi runtime cả Qwen lẫn search cho từ đã biết. WordNet hỗ trợ POS và sense-specific synsets; JMdict là Japanese multilingual lexical database. 
 Không cache key "match"; cache key phải chứa ít nhất source language, normalized surface form, Vietnamese meaning/sense identifier, POS, query schema version và ranker version.

Schema tối thiểu:

python
Copy
@dataclass(frozen=True)
class SenseKey:
    lang: str
    lemma: str
    vi_meaning_norm: str
    pos: str
    schema_version: int

def resolve(entry, db):
    key = make_key(entry)
    row = db.get_verified(key)
    if row and row.quality_gate_passed:
        return row                 # exact verified fast path
    row = db.get_query_only(key)
    if row:
        return search_and_rank(row.query)
    return fallback_model(entry)   # rare path
Không có model nhỏ nào được tự động dùng trong fallback_model cho đến khi pass cùng 78-word gate. Nếu muốn thử Qwen/Qwen3-0.6B, GGUF Q4_K_M chỉ khoảng 484 MB, nhưng đây là tiết kiệm bộ nhớ chứ không phải bằng chứng semantic equivalence. 
 SmolLM2 có các bản 135M/360M và Apache-2.0 base models, nhưng cũng không có bằng chứng sẵn rằng chúng giữ route/query của Word Orbit. 
 Với fine-tune, không nên đưa một con số “cần N labels” phổ quát; hãy tạo learning curve 50/100/200/400/... examples và giữ nguyên 78-word set làm external gate không dùng training.

Nếu fallback vẫn là Qwen3-1.7B, rút output thành dạng:

json
Copy
{"r":"object","q":"red apple fruit"}
và dùng grammar để cấm prose. llama.cpp hỗ trợ nhiều backend CUDA/Vulkan/OpenVINO; nên pin commit hash thay vì tự coi master là semantic version ổn định. 
 Flags nên benchmark:

text
Copy
--ctx-size 512
--batch-size 128
--ubatch-size 128
--n-gpu-layers 99
--flash-attn on
--threads 4
--grammar-file route_query.gbnf
Các giá trị batch/context ở trên là điểm khởi đầu đề xuất, không phải cấu hình đã benchmark. Dùng context nhỏ vì tác vụ chỉ cần word + Vietnamese meaning + enum/query ngắn; Qwen3 có context tối đa lớn hơn rất nhiều, nhưng sử dụng context 32k cho tác vụ này không mang lợi ích. 

Streaming scheduler và atomic ready
Đây là tối ưu không thay đổi output. Bản chất là bỏ các barrier kiểu “Qwen xong 20 từ rồi mới search”, “download xong tất cả mới rank”.

python
Copy
q_search   = asyncio.Queue(maxsize=8)
q_rank     = asyncio.Queue(maxsize=24)
q_finalize = asyncio.Queue(maxsize=12)

async def route_worker(item):
    plan = await resolve_or_model(item)
    await q_search.put((item, plan))

async def search_worker():
    while True:
        item, plan = await q_search.get()
        candidates = await fetch_candidates(plan, limit=K)
        await q_rank.put((item, candidates))

async def rank_worker():
    batch = await gather_microbatch(q_rank, max_images=32, max_wait_ms=30)
    scored = rank_siglip(batch)
    for item, result in scored:
        await q_finalize.put((item, result))

async def finalize_worker():
    ...
    atomic_write_temp_then_rename(...)
    mark_ready_only_after_validation(...)
max_images=32 và max_wait_ms=30 là benchmark knobs, không defaults đã được chứng minh. Cần log queue wait; nếu rank queue thường rỗng thì GPU không phải bottleneck, còn nếu queue tăng liên tục thì search nhanh hơn rank và batch size có giá trị.

Giữ ranker hiện tại, tối ưu cách feed trước khi đổi model
Hugging Face docs cho phép lấy text embeddings riêng bằng get_text_features; preprocessing SigLIP2 chuẩn gồm lowercasing và padding/truncation tới max_length=64, vì vậy text embedding cho cùng query có thể cache mà không thay output. 
 Đây là bước an toàn hơn đổi sang base-224.

python
Copy
model = AutoModel.from_pretrained(
    "google/siglip2-so400m-patch16-384",
    torch_dtype=torch.float16,
).eval().to("cuda")

@torch.inference_mode()
def encode_images(pixel_values):
    with torch.autocast("cuda", dtype=torch.float16):
        x = model.get_image_features(pixel_values=pixel_values)
    return torch.nn.functional.normalize(x.float(), dim=-1)

# text_features computed once per unique query and cached
# all candidates from multiple words are micro-batched together
FP16 cần được regression-tested vì hệ thống hiện tại của dự án có text CPU fp32/vision CUDA; không được gọi nó là exact cho đến khi logit/ranking agreement được đo. Nếu muốn ONNX, onnxruntime 1.32.0 là bản PyPI hiện tại tôi xác minh tại ngày nghiên cứu; CUDA EP hỗ trợ NVIDIA CUDA GPU, còn DirectML là fallback Windows DX12 rộng hơn. 
 TensorRT trên GTX 1650/Turing đáng thử nhưng tôi không tìm thấy benchmark chính thức SigLIP2-so400m-384 trên GTX 1650, nên không có cơ sở để đưa images/s như số đo. Cần export model và benchmark chính máy đích trước khi đưa TensorRT vào architecture.

Đừng dùng OCR prefilter để loại ảnh sớm nếu chưa đo false reject. Một prefilter an toàn hơn là decode failure, dimensions quá nhỏ theo policy hiện tại, exact duplicate hash/perceptual near-duplicate; OCR-text-area có thể loại đúng những hình minh họa hữu ích có label, vì vậy tất cả ảnh bị OCR reject trên 78-word test phải được audit.

Audio, máy yếu và lựa chọn sinh ảnh
gTTS có rủi ro vận hành lớn hơn chi phí compute vì nó phụ thuộc một speech endpoint không documented. 
 Vòng hai nên ưu tiên audio cache by (language, normalized surface, reading, voice, engine_version) trước khi thay engine. Với Japanese, key phải chứa reading; cùng kanji có thể có nhiều cách đọc. Lazy audio chỉ hợp lệ nếu UI đánh dấu item chưa fully ready; nếu định nghĩa hiện tại yêu cầu EN+JA audio trước ready, không được dùng lazy audio để báo T5 đẹp hơn.

Trong các offline engines được yêu cầu nghiên cứu, MeloTTS là ứng viên rõ ràng hơn cho EN+JA: repo chính thức liệt kê English và Japanese, nói CPU inference đủ nhanh cho real-time, và code là MIT. 
 Tuy vậy, “real-time CPU” không đồng nghĩa “nhanh hơn gTTS trên i5-10300H”; chưa có benchmark trực tiếp cho hardware này trong nguồn chính thức tôi tìm được. Cần đo real-time factor và đặc biệt Japanese reading + pitch-accent correctness bằng người bản ngữ. Kokoro-82M có Apache-2.0 và checkpoint repo khoảng 363 MB, nhưng model card chính hiện mô tả base model là English dù release có nhiều language/voice; Japanese support/voice cụ thể phải audit ở implementation trước khi chọn. 
 Style-Bert-VITS2 chạy inference CPU và tập trung tốt vào Japanese, nhưng repository có AGPL-3.0 cùng thành phần LGPL-3.0, làm distribution/compliance phức tạp hơn một public university game. 
 Vì vậy thứ tự thử là cache gTTS → benchmark MeloTTS EN/JA → chỉ sau đó cân nhắc engine khác.

AI-generated images không nên nằm trên critical path. SD-Turbo là one-step 512×512 model, nhưng model card thừa nhận hạn chế về photorealism, faces và text; SDXL-Turbo cũng one-step capable nhưng lớn hơn. 
 SDXS-512 paper báo khoảng 100 FPS, nhưng đó là trên “single GPU” của paper chứ không phải GTX 1650 4 GB, nên con số đó không được chuyển sang laptop này. 
 LCM-LoRA giảm sampling xuống 2–8 steps nhưng cần base Stable Diffusion model; license adapter là OpenRAIL++ và license base phải kiểm riêng. 
 Stability AI hiện dùng Community License cho sd-turbo, trong đó research/noncommercial được phép nhưng distribution có attribution/Notice obligations và commercial use có điều kiện doanh thu; cần review licence riêng nếu public repo bundle weights. 
 Vì Word Orbit yêu cầu “found image” và accuracy thắng speed, generated images chỉ nên là opt-in, owner-approved, labelled generated, không dùng để lấp missing.

Kế hoạch benchmark và điều kiện pass/fail
Thí nghiệm vòng hai cần tách quality experiment khỏi speed experiment. Không được thay candidate set rồi nói model “giữ accuracy” chỉ vì trên candidates mới nó vẫn chọn một ảnh hợp lý; muốn xác định một optimization có thay ranker không, phải replay frozen candidates.

Bộ 78 từ: freeze raw candidate pixels, current query, current chosen image, current SigLIP logits/penalty, current audio, label good/ok/bad/none. Với mọi thay đổi scheduler/cache thuần túy, yêu cầu 78/78 cùng final asset/hash. Với FP16/ONNX/batch/thumbnail hoặc model mới, báo top-1 agreement; dùng ≥77/78 (98.7%) chỉ làm screening threshold, sau đó relabel toàn bộ changed picks, và hard gate cuối vẫn là good ≥52, bad ≤2, no new bad. Query/router mới phải replay cả 78 entries; mọi changed query/route được review và run search trên một snapshot/frozen search fixture nếu muốn so model độc lập với biến động web. Không dùng 78-word set để train tiny classifier/LoRA; tạo tập train/validation riêng rồi chỉ dùng 78 làm final untouched test.

Workbook 20 từ timing phải có bốn chế độ riêng: offline frozen candidates + frozen audio, offline rank only, live search + cached audio, fully live. Mỗi chế độ chạy cold/warm; cold phải định nghĩa rõ “process restart”, “filesystem cache dropped hay không”, “models đã tải local hay chưa”. Log P50/P90 qua ít nhất nhiều repeat đủ để thấy network variance; con số repeat cụ thể nên chọn sau pilot variance thay vì tùy ý chốt trước. T5 được tính khi 5 words fully validated, không khi text/query xuất hiện.

T100 phải có workload riêng chứ không nhân T20 × 5; streaming có startup amortization nhưng rate limits/network tails có thể xấu hơn khi job dài. ddgs không công bố rate-limit contract đáng tin cậy trong package docs, vì vậy concurrency phải tăng dần và dừng trước khi error/retry rate tăng; không dùng proxy rotation hay biện pháp né rate limit. 

Resource matrix trên A/B/C phải log: peak process RSS, host available memory minimum, GPU dedicated/shared memory, peak VRAM, disk read/write bytes, network bytes, load time từng model, queue depth và provider fallback. Docker Desktop system requirement 8 GB và WSL2/virtualization requirements phải được xem là compatibility gate, không phải inference-capability gate. 
 Với native package, PyInstaller hiện có bản 6.22.3 nhưng kích thước wheel ~1.5 MB không đại diện cho bundled application; install size phải đo artifact sau khi bundle Python runtime, ORT/OpenVINO/model weights. 
 OpenVINO 2026.4.1 Windows wheel được PyPI liệt kê khoảng 85.1 MB, cũng chưa bao gồm model. 

Pass/fail cuối cùng: Tier A pass nếu cold/warm đều được báo riêng, warm T5≤45 s và T20≤120 s trên live network workload đã định nghĩa; cold target có thể có budget riêng nếu startup model chưa đạt. Tier B pass khi T5≤90 s, T20≤300 s. Tier C chỉ pass local-generation nếu T5≤180 s và quality gate giữ nguyên; nếu không, profile C phải tự động chuyển sang prebuilt mode, không chạy pipeline chất lượng thấp hơn. Tier D không có generation test. Mọi tier phải pass import+validation của cùng Content Pack và cho cùng gameplay media.

Rủi ro, giới hạn bằng chứng và quyết định kiến trúc
Không có benchmark công khai đáng tin cậy tôi tìm được cho google/siglip2-so400m-patch16-384 trên GTX 1650 4 GB, nên mọi images/s hoặc thời gian ranking nêu trong báo cáo này đều được ghi là ước lượng. Tương tự, không có SLA chính thức cho DuckDuckGo/Bing thông qua ddgs, không có benchmark gTTS clip latency chuẩn cho i5-10300H, và không có bằng chứng rằng Qwen3-0.6B/SmolLM2 giữ nguyên query/route của Qwen3-1.7B trên tác vụ Word Orbit. Vì vậy ba ý tưởng quan trọng nhất đều cố ý không phụ thuộc vào giả định đó: reuse verified data, streaming scheduling và batching/caching cùng ranker.

Round một chỉ có phần tóm tắt trong tài liệu đính kèm chứ tôi không có full benchmark workbook/repository/traces; do đó tôi không thể xác nhận root cause của load spike 117 s hay phân bổ 366 s. 
 WSL2 có cơ chế reclaim unused memory và Docker docs giải thích nó giúp tránh page cache giữ RAM, nhưng điều đó chỉ làm “page cache pressure” thành một giả thuyết hợp lý, không phải bằng chứng cho run của Word Orbit. 

Kết luận triển khai là: đừng đặt mục tiêu 60 giây cho 20 từ bằng một model nhanh hơn; đặt mục tiêu bằng cách làm cho phần lớn từ không cần model và không cần search live. Giữ player hoàn toàn độc lập với AI; giáo viên có thể build một lần và distribute pack cho cả lớp. Fast path theo sense + verified asset/query table là phương án duy nhất vừa giúp Tier A đạt vùng 45/120 s, vừa giúp Tier C/D gần như “không cần AI”, đồng thời không làm giảm quality. Native Windows runtime nên là hướng end-user chính, Docker giữ cho development/reproducibility. Các thay đổi model — Qwen3-0.6B, SigLIP2-base-224, offline TTS mới — chỉ được promote sau khi 78-word gate chứng minh không regression. Đây là đường kiến trúc có khả năng cao nhất đạt Tier A khoảng 32–45 s / 82–115 s / 290–355 s ở workload có fast-path coverage tốt, trong khi với 20 từ chưa từng thấy và live search 100%, báo cáo này chưa có bằng chứng đủ mạnh để hứa ≤120 s; mức 125–190 s là floor thiết kế thực tế hơn cho đến khi profiling run chứng minh search/download và rank cost thấp hơn các ước lượng trên.
