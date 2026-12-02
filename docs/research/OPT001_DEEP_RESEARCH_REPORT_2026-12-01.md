# OPT-001 deep-research report (GPT, pasted by owner 2026-12-01)

> Source: ChatGPT Deep Research answer to `DOCKER_MODEL_DEEP_RESEARCH_PROMPT_v0.1.md`. Kept verbatim as input data. Versions, dates, benchmark numbers and licence claims in it are the report's own and are **not verified** by the project. See `OPT001_PLAN_v0.1.md` for what the project accepts.

---

Word Orbit: kiến trúc Local-AI thích ứng từ laptop GTX 1650 xuống máy yếu
Tóm tắt điều hành
Hướng có tỷ lệ lợi ích / giờ công cao nhất cho Word Orbit không phải là thay ngay Qwen hay SigLIP2 bằng model nhỏ hơn, mà là giữ hai model đã có quality baseline, giảm footprint và bỏ “global barrier” hiện tại. Cụ thể, ưu tiên đầu tiên là A/B Qwen3-1.7B dưới dạng GGUF Q4_K_M bằng llama.cpp/llama-cpp-python, dùng constrained JSON, và thử giữ nó đồng thời với chỉ vision tower của siglip2-so400m-patch16-384 ở FP16 trên GPU, trong khi text tower vẫn ở CPU. File Qwen3-1.7B Q4_K_M hiện là 1.28 GB, so với 4.07 GB F16; llama.cpp hỗ trợ CUDA và Vulkan trên Windows/Linux, còn GTX 1650 là Turing compute capability 7.5, phù hợp với CUDA và bitsandbytes 4-bit/8-bit. 
 Một export ONNX độc lập cho SigLIP2 SO400M cho thấy vision tower FP16 có file khoảng 891 MB, nhưng đây không phải bằng chứng VRAM runtime và phải benchmark thực tế trên GTX 1650. 
 Nếu co-residency không ổn, phương án thứ hai là first-batch flush: Qwen xử lý khoảng sáu từ, giải phóng GPU, SigLIP hoàn thiện năm từ đầu để phát hành partial pack, sau đó quay lại Qwen. Phương án thứ ba là giữ pipeline tuần tự nhưng thêm persistent/mmap model + cache asset đã xác thực + deterministic rule path trước LLM, giúp cả máy tham chiếu lẫn máy CPU-only mà không thay đổi quality model. Với máy 8 GB RAM, Docker Desktop chỉ vừa chạm yêu cầu RAM hệ thống tối thiểu chính thức 8 GB, nên không nên quảng bá đó là cấu hình “generate pack” mặc định; Word Orbit nên cho các máy này chơi Content Pack bình thường, còn generation chỉ bật khi runtime probe xác nhận đủ free/committed memory, hoặc chuyển sang native local worker nhẹ hơn. 
 Windows 10 cũng đã hết vòng đời hỗ trợ tiêu chuẩn ngày 14 October 2025, vì vậy Windows 11 nên là cấu hình được khuyến nghị cho các build mới dù máy hiện tại vẫn có thể tiếp tục chạy. 
 Tôi không có quyền truy cập một báo cáo Deep Research hoàn chỉnh từ phiên trước; trong ngữ cảnh hiện tại chỉ có yêu cầu nghiên cứu gốc, dữ liệu/log do bạn cung cấp và phản hồi tóm tắt trước đó, nên báo cáo dưới đây tái dựng toàn bộ phần gốc, kiểm tra lại nguồn và tích hợp nghiên cứu về máy yếu thành một kiến trúc thống nhất.

Kiến trúc thích ứng và các tầng phần cứng
Điểm kiến trúc quan trọng nhất là tách “chơi game” khỏi “tạo Content Pack”. Unity chỉ cần pack đã được validate; model, Docker và network TTS/search không phải điều kiện để học từ vựng. Điều này cho phép hỗ trợ laptop rất yếu mà không cần làm suy giảm quality gate của generator.

Ma trận phần cứng
Các mức dưới đây là đề xuất thiết kế, không phải benchmark đã đo, trừ hàng máy tham chiếu ghi rõ dữ liệu dự án.

Tier	Chơi pack	Generate pack	Runtime khuyến nghị	Trạng thái
RAM 4 GB, iGPU	Có thể, phải benchmark Unity riêng	Không	Không chạy AI	Player-only, mục tiêu thiết kế
RAM 8 GB, CPU cũ không AVX2	Có	Không mặc định	Native worker chỉ nếu probe an toàn; nếu không thì refuse/defer generation	Không hỗ trợ generation chính thức
RAM 8 GB, CPU AVX2, iGPU	Có	Có điều kiện	Native llama.cpp CPU; ranker tuần tự; không giữ hai model	Experimental
RAM 16 GB, CPU-only AVX2	Có	Có	Native worker hoặc Docker CPU; Qwen GGUF; ranker CPU/ONNX	Supported fallback sau benchmark
RAM 8–16 GB + NVIDIA 2 GB VRAM	Có	Có điều kiện	Qwen CPU/partial GPU; ranker GPU từng phase	Experimental
RAM 16 GB + GTX 1650 4 GB	Có	Có	Docker hiện tại; mục tiêu Q4 co-resident hoặc first-batch flush	Reference
RAM 16 GB + NVIDIA 6–8 GB VRAM	Có	Có	GPU-first, có thể giữ hai model nếu A/B pass	Recommended accelerator

Docker Desktop cho Windows hiện yêu cầu 8 GB system RAM, WSL2, SLAT và hardware virtualization; vì vậy máy tổng RAM 8 GB không còn headroom đáng tin cậy cho Windows, Unity, Docker VM và model cùng lúc. 
 Nói cách khác, “Docker chạy được trên 8 GB” không đồng nghĩa “Word Orbit generation chạy tốt trên 8 GB.”

Trên WSL2, .wslconfig mặc định cấp tối đa 50% RAM Windows cho VM; swap mặc định bằng 25% memory size, và autoMemoryReclaim hiện có ba mode disabled, gradual, dropCache. 
 Với máy tham chiếu, cap 6656 MB là dữ liệu dự án. Tôi không khuyến nghị tăng cap đơn giản để “chữa OOM”: khi host từng chỉ còn 0.1 GB free theo log người dùng, tăng VM ceiling có thể làm Windows/UI tệ hơn.

Một policy runtime phù hợp hơn là kiểm tra available RAM, commit charge, page file, VRAM free, CPU ISA và foreground state, không chỉ model máy. Với CPU, llama.cpp có nhiều backend; official build hỗ trợ CUDA và Vulkan trên Windows/Linux, SYCL hỗ trợ Intel GPU, và OpenVINO backend được thiết kế cho Intel CPU/GPU/NPU. 
 Tuy nhiên không nên mặc định rằng mọi Intel/AMD iGPU sẽ sử dụng được qua Docker/WSL2; NVIDIA CUDA trên WSL2 có tài liệu chính thức và NVIDIA lưu ý Docker Container Toolkit trong WSL chỉ hỗ trợ --gpus all, đồng thời một số Unified Memory/pinned-memory capability bị hạn chế. 

CPU tham chiếu i5-10300H có AVX2 theo Intel; với máy khác, nên probe CPUID thay vì suy ra từ tên CPU. 
 Đối với máy không AVX2, CPU LLM vẫn có thể có đường chạy scalar/SSE tùy build, nhưng throughput có thể thấp đến mức trải nghiệm không phù hợp; vì thiếu benchmark Word Orbit trên những CPU này, tôi coi generation trên no-AVX2 là unsupported mặc định.

RAM budget và phản ứng khi thiếu tài nguyên
Với số liệu dự án, Qwen hiện khoảng 3.8 GB RAM, SigLIP khoảng 4.3 GB, VM peak lớn nhất khoảng 5.0 GB; đây là số đo người dùng cung cấp, không phải số từ web. Điều đáng chú ý là cả hai con số “RAM model” không cộng trực tiếp thành peak vì model không đồng thời resident ở cấu hình hiện tại.

Qwen3-1.7B-GGUF có các file chính thức/community-maintained phổ biến: Q4_K_M 1.28 GB, Q8_0 2.17 GB, F16 4.07 GB. 
 Đó là file weight, không phải tổng RSS/VRAM. KV cache, allocator, CUDA context, token buffers và page cache vẫn cộng thêm. Vì Word Orbit prompt/output rất ngắn, context nên khóa thấp, ví dụ n_ctx=1024 hoặc thấp hơn sau khi đo token thật, thay vì giữ context mặc định lớn của model. Đây là đề xuất, không phải requirement của Qwen.

Scheduler nên có các guard sau: nếu host available RAM xuống dưới một ngưỡng bảo thủ do dự án tự chọn, pause generation; không load model thứ hai trên low-RAM profile; queue ảnh và TTS bounded; hạ CPU thread count khi Unity foreground; OOM chỉ retry một lần với profile nhỏ hơn rồi fail rõ ràng; partial pack chỉ publish sau hash/validation atomic; cancel phải giữ những asset đã valid và có provenance.

Docker so với native Windows worker
Giữ Docker làm baseline. Nó hiện đã hoạt động, tái lập môi trường tốt và phù hợp repo đại học. Native worker nên là optional low-resource mode, không phải rewrite.

llama.cpp có prebuilt Windows, CUDA và Vulkan support; llama-cpp-python hiện khai báo Python 3.14 support, nhưng CUDA prebuilt wheels của package chỉ liệt kê Python 3.10–3.12, vì vậy Python 3.14 + CUDA có thể buộc build source hoặc dùng executable llama.cpp riêng thay vì Python binding. 
 Đây là lý do thực tế để cân nhắc đóng gói một llama-server.exe hoặc llama-cli.exe pinned revision thay vì kéo toàn bộ CUDA/PyTorch stack vào native worker.

Project versions bạn nêu là có thật: transformers 5.17.0 được phát hành trên PyPI ngày 9 September 2026 và hỗ trợ Python 3.10–3.14; torch 2.14.0 có CPython 3.14 wheels. 
 Tuy nhiên cả hai hiện đã có release mới hơn, nên build production nên pin toàn bộ dependency + SHA256 thay vì “latest”.

Với native CPU/iGPU, ONNX Runtime chạy Windows và cung cấp CPU, CUDA, DirectML, OpenVINO cùng nhiều execution providers; Microsoft mô tả DirectML là ở trạng thái “sustained engineering”, nên cho Intel CPU/iGPU tôi ưu tiên thử OpenVINO trước DirectML. 

Xếp hạng phương án theo lợi ích trên giờ công
Các timing dưới đây dùng baseline do người dùng cung cấp: T5 = 264 s, T20 = 366 s, cold load Qwen 3 s, SigLIP 13 s. Mọi timing mới đều là ước lượng, không phải benchmark. Tôi suy ra thô rằng phần sau T5 còn 102 s cho mười lăm từ cuối; nếu ranking gần tuyến tính thì khoảng 6–7 s/word là một xấp xỉ rất thô. Đây chỉ dùng để xây range test, không phải dự báo sản phẩm.

Hạng	Option	T5 dự kiến trên máy tham chiếu	T20 dự kiến	VRAM	RAM	Quality risk	Effort	Licence	Nguồn
1	Qwen3-1.7B Q4_K_M + llama.cpp CUDA + SigLIP vision FP16 co-resident + JSON grammar	Ước lượng 70–140 s	Ước lượng 200–310 s	Ước lượng 2.5–3.6 GB peak, phải đo	thấp hơn baseline	Trung bình: quantization	ước lượng 8–16 h	Qwen Apache-2.0; llama.cpp MIT; SigLIP2 Apache-2.0	Q4 file 1.28 GB; SigLIP2 Apache-2.0; CUDA/Vulkan support. 
2	First-batch flush: Qwen sáu từ → SigLIP năm từ → Qwen tiếp	Ước lượng 105–150 s	Ước lượng 360–430 s với FP16 hiện tại; thấp hơn nếu Q4	một model/lần	gần baseline	Rất thấp nếu model không đổi	ước lượng 4–8 h	Không đổi	Dựa trên measured project timing; không cần model mới
3	Qwen Q4 persistent/mmap + pipeline tuần tự hiện tại	Ước lượng 180–250 s	Ước lượng 290–350 s	~Qwen Q4 hoặc SigLIP riêng	giảm	Trung bình	ước lượng 6–12 h	Apache-2.0/MIT	GGUF size và llama.cpp support. 
4	Giữ Qwen, SigLIP2 FP16 + batch candidate images + cache text embeddings	Ước lượng 210–260 s	Ước lượng 315–355 s	SigLIP vision < FP32	gần baseline	Thấp	ước lượng 3–6 h	Apache-2.0	SigLIP2 SO400M Apache-2.0; FP16 export tồn tại. 
5	bitsandbytes 4-bit Qwen	Ước lượng 90–170 s nếu full-GPU	Ước lượng 220–330 s	thấp hơn FP16 đáng kể	giảm	Trung bình	ước lượng 4–8 h	bitsandbytes MIT; Qwen Apache-2.0	Turing CC 7.5 hỗ trợ LLM.int8 và NF4/FP4. 
6	Qwen3-0.6B / Qwen2.5-1.5B thay Qwen3-1.7B	Chưa nên dự báo	Chưa nên dự báo	thấp	thấp	Cao cho semantics	ước lượng 8–20 h A/B	Apache-2.0	Qwen3-0.6B 0.6B params; Qwen2.5-1.5B 1.54B, hỗ trợ Japanese và Vietnamese. 
7	MobileCLIP2 / SigLIP2-base thay ranker	Chưa dự báo trước A/B	Chưa dự báo	thấp hơn	thấp hơn	Cao đối với top-1	ước lượng 12–24 h	MobileCLIP2 weights Apple ML Research Model TOU; SigLIP2 Apache-2.0	MobileCLIP2-S0/S2 nhỏ hơn nhiều, nhưng weights không Apache/MIT. 
8	Native Windows CPU-only mode	Ước lượng nhiều phút	Ước lượng 8–25 phút trên 4c/8t AVX2, cần benchmark	0	mục tiêu ≤ 10–12 GB host total, chưa benchmark	Thấp nếu giữ model	ước lượng 20–40 h	llama.cpp MIT + model licenses	Native Windows/Vulkan/CUDA supported. 

Các timing rank không nên được ghi vào README như performance promise. Chúng là range để thiết kế experiment.

Quantization: lựa chọn nào đáng thử
GGUF Q4_K_M đứng đầu vì file có sẵn 1.28 GB, llama.cpp hỗ trợ Windows, CUDA, Vulkan và CPU cùng một format, rất phù hợp adaptive hardware. 
 Chất lượng thực tế cho task Word Orbit chưa có benchmark công khai nào thay thế được label set của bạn; mô tả “balanced quality” trong các GGUF repos chỉ là heuristic, không phải bằng chứng task-specific. 

bitsandbytes là lựa chọn thứ hai vì integration ít code. Current docs hỗ trợ LLM.int8() từ compute capability 7.5 và NF4/FP4 từ compute capability 6.0; GTX 1650 Turing CC 7.5 đáp ứng. 
 Tôi sẽ thử NF4 với bnb_4bit_compute_dtype=torch.float16, không phải BF16 vì máy mục tiêu Turing.

GPTQ/AWQ đáng làm sau GGUF. Transformers hỗ trợ GPTQ/AWQ và bitsandbytes; tài liệu hiện tại ghi AWQ là 4-bit pre-quantized path. 
 Ưu điểm là CUDA inference tốt, nhược điểm là thêm tooling/calibration và deployment matrix.

CTranslate2 hỗ trợ quantization/compute types và CUDA, nhưng task dùng Qwen3-specific chat/model support cần xác nhận conversion thực tế trước khi chọn; docs khuyến nghị FP16 trên CUDA và expose get_supported_compute_types. 
 Với Word Orbit, nó không có lợi thế deployment rõ bằng GGUF.

ONNX Runtime GenAI là lựa chọn Windows tốt về dài hạn và Microsoft hỗ trợ CUDA package, quantization và GenAI model builder, nhưng conversion effort cao hơn cho một project đại học. 

ExLlamaV2 là CUDA-first và hợp với quantized LLM, nhưng yêu cầu CUDA/toolchain và ecosystem server riêng; với requirement CPU fallback + heterogeneous laptops, nó không phù hợp bằng llama.cpp làm runtime chính. 

vLLM không phải lựa chọn tốt cho laptop này: official docs nói Windows không được hỗ trợ native, cần WSL hoặc community fork, và CPU path nhắm nhiều hơn tới server-class deployment; x86 CPU mode yêu cầu AVX2 tối thiểu ở mức limited features. 

Có thể fit Qwen và SigLIP2 cùng 4 GB VRAM không?
Khả năng có, nếu chỉ vision tower SigLIP ở GPU và Qwen là Q4, nhưng chưa thể khẳng định trước benchmark.

Qwen3-1.7B Q4_K_M có file 1.28 GB. 
 Một ONNX export độc lập tách SigLIP2 cho thấy vision FP16 khoảng 891 MB, text FP16 khoảng 1.42 GB; project hiện đã để text tower trên CPU, nên GPU chỉ cần vision. 
 Tổng file weights của hai phần GPU vì thế khoảng 2.17 GB, nhưng runtime sẽ lớn hơn do CUDA context, workspace, KV cache, llama.cpp buffers và activation. Con số 2.5–3.6 GB peak trong bảng là ước lượng của tôi, không phải source measurement.

Nếu dùng Qwen Q8_0 thì file riêng đã 2.17 GB; headroom kém hơn đáng kể. 
 Vì vậy Q4_K_M là điểm thử đầu tiên.

SigLIP2 FP16 cần A/B. Turing có CUDA FP16 support, nhưng không có nguồn nào chứng minh top-1 của 78-word Word Orbit set giữ nguyên. Model repo chính thức lưu SO400M checkpoint dạng file khoảng 4.54 GB và Apache-2.0; SO400M variant được mô tả là khoảng 400M class vision backbone, nhưng full text+vision checkpoint lớn hơn do text tower. 
 Chuyển dtype có thể thay đổi logits sát threshold, do đó cần recalibrate threshold −5.0 trên cùng fixed candidate set; không được lấy raw threshold của FP32 sang backend/model khác.

Ba phương án triển khai cụ thể
Phương án ưu tiên: Qwen GGUF Q4_K_M + grammar + SigLIP vision FP16 co-resident
llama-cpp-python 0.3.37 hiện là release PyPI ngày 15 November 2026, hỗ trợ Python classifier tới 3.14, MIT; CUDA prebuilt wheel support riêng hiện được liệt kê cho Python 3.10–3.12, nên Docker Python 3.14 nên build source hoặc gọi llama-server binary để giảm rủi ro packaging. 
 llama.cpp hỗ trợ CUDA và Vulkan trên Windows/Linux. 

Pseudo-code tối thiểu:

python
Copy
from llama_cpp import Llama
import json

llm = Llama(
    model_path="/models/Qwen3-1.7B-Q4_K_M.gguf",
    n_ctx=1024,
    n_batch=128,
    n_gpu_layers=-1,
    n_threads=3,
    verbose=False,
)

schema = r'''
{
  "type": "object",
  "properties": {
    "word_type": {
      "type": "string",
      "enum": ["CONCRETE", "ACTION", "STATE", "ABSTRACT"]
    },
    "route": {"type": "string"},
    "query": {"type": "string"}
  },
  "required": ["word_type", "route", "query"],
  "additionalProperties": false
}
'''

result = llm.create_chat_completion(
    messages=[
        {
            "role": "system",
            "content": SYSTEM_PROMPT
        },
        {
            "role": "user",
            "content": f"word={word}\nvi_meaning={meaning}"
        }
    ],
    temperature=0.0,
    max_tokens=80,
    response_format={
        "type": "json_object",
        "schema": schema
    },
)

obj = json.loads(result["choices"][0]["message"]["content"])
llama.cpp có JSON-schema-to-grammar machinery; XGrammar và Outlines cũng cung cấp constrained structured generation, và Outlines quảng bá valid JSON theo schema. 
 Điều quan trọng: grammar chỉ loại syntax failure. Nó không sửa semantic error như match → sai nghĩa hay dive → query không trực quan.

SigLIP nên load explicit FP16 vision tower và giữ text tower CPU như hiện tại:

python
Copy
import torch
from transformers import AutoModel, AutoProcessor

model_id = "google/siglip2-so400m-patch16-384"

model = AutoModel.from_pretrained(
    model_id,
    torch_dtype=torch.float16,
    low_cpu_mem_usage=True,
)

model.vision_model.to("cuda", dtype=torch.float16)
model.text_model.to("cpu", dtype=torch.float32)
model.eval()

processor = AutoProcessor.from_pretrained(model_id)
Trong implementation thật phải kiểm tra tên submodule theo transformers 5.17.0 và model class, không hard-code nếu API khác. transformers 5.17.0 là version đã phát hành chính thức và hỗ trợ Python 3.14. 

Nếu load cả hai cùng lúc gây OOM, không retry vô hạn: fallback ngay sang profile “swap”.

Phương án an toàn nhất: first-batch flush
Không cần đổi model để thử ý tưởng scheduler:

python
Copy
FIRST_BATCH = 6

qwen.load()
for item in words[:FIRST_BATCH]:
    classify_and_search(item)

qwen.unload()
cuda_empty_cache()

siglip.load()
for item in words[:5]:
    rank_candidates(item)
    maybe_publish_partial_pack()

siglip.unload()
cuda_empty_cache()

qwen.load()
for item in words[FIRST_BATCH:]:
    classify_and_search(item)

qwen.unload()

siglip.load()
for item in words[5:]:
    rank_candidates(item)
    maybe_publish_growth_pack(step=2)
Ước lượng T5 của tôi khoảng 105–150 s trên baseline nếu per-word Qwen và ranking gần tuyến tính. Cách suy ra: T5 hiện 264 s bị khóa bởi toàn bộ hai mươi Qwen calls; chạy sáu từ trước khi swap loại khoảng mười bốn calls khỏi critical path. Đây là ước lượng từ log người dùng, không phải benchmark.

Nhược điểm là T20 có thể tăng vì thêm swap và reread. Nếu model file bị reclaim khỏi page cache, đây có thể rất tệ — project đã từng đo reread Qwen 117 s dưới memory pressure. Vì vậy first-batch flush hợp nhất với Q4 GGUF/persistent mmap sẽ tốt hơn first-batch bằng FP16 model hiện tại.

Phương án ít rủi ro chất lượng: giữ model, tối ưu ranking + cache
SigLIP candidate ranking hiện chỉ có bốn ảnh mỗi từ; thay vì gọi encoder ảnh lần lượt, gom candidate thành batch. Text prompts cho route/penalty có thể cache embedding theo canonical prompt.

python
Copy
with torch.inference_mode():
    pixel_values = processor(
        images=all_candidate_images,
        return_tensors="pt"
    ).pixel_values.to("cuda", dtype=torch.float16)

    image_features = model.get_image_features(
        pixel_values=pixel_values
    )

# text_features cached by canonical prompt
scores = score_against_cached_text(image_features, text_features)
Batching tăng GPU utilization mà không thay model hoặc candidate semantics. Nếu nhiều từ cùng route dùng prompt giống nhau, cache text embedding tránh encode lặp. Đây là thay đổi low quality risk, nhưng threshold vẫn phải validate vì FP16/logit path có thể khác.

Nếu muốn giảm ranker, siglip2-base-patch16-224 có checkpoint Apache-2.0 chính thức. 
 MobileCLIP2 rất hấp dẫn về compute: official Apple repo báo MobileCLIP2-S0 có image/text parameter counts 11.4M + 63.4M, còn S2 là 35.7M + 63.4M, nhưng latency họ công bố đo trên iPhone 12 Pro Max, không phải GTX 1650/Windows, nên không được dùng để dự báo Word Orbit timing. 
 Quan trọng hơn, code MobileCLIP là MIT nhưng model weights dùng Apple ML Research Model TOU, mang điều kiện nghiên cứu riêng; nếu repo public muốn redistribution đơn giản, SigLIP2 Apache-2.0 thuận lợi hơn. 

OpenCLIP code là MIT, nhưng license checkpoint phải kiểm riêng từng weights. 
 EVA-CLIP repo/checkpoints được ghi MIT nhưng model lớn không phù hợp mục tiêu “cheaper ranker”. 

Model nhỏ cho bước Qwen
Qwen3-0.6B là Apache-2.0, 0.6B parameters, context 32,768. 
 Qwen2.5-1.5B-Instruct là Apache-2.0, 1.54B parameters và model card ghi hỗ trợ cả Japanese và Vietnamese. 
 Hai model này đáng A/B hơn các model khác vì language coverage phù hợp trực tiếp.

Phi-4-mini-instruct là MIT nhưng lớn hơn mục tiêu nhỏ, và model card chính thức cảnh báo V100 hoặc GPU cũ hơn nên dùng attn_implementation="eager"; vì GTX 1650 thuộc Turing nhưng không phải hardware họ test, không có lợi thế rõ. 

Gemma 3 1B dùng Gemma license, yêu cầu chấp nhận terms thay vì Apache/MIT, nên redistribution trong public academic repo phức tạp hơn. 
 Llama 3.2 1B dùng Llama 3.2 Community License với attribution và “Built with Llama” obligations, cũng kém đơn giản hơn Apache-2.0. 
 SmolLM3 là 3B model và Apache-2.0, vì vậy không phải candidate “nhỏ hơn” hợp lý cho laptop 4 GB. 

Fine-tuned/distilled tiny model có thể là hướng rất tốt vì task cực hẹp, nhưng chỉ sau khi tách train/validation/test. Không được fine-tune trên toàn bộ 78 rồi báo lại score trên cùng 78. Nên giữ một holdout chưa dùng trong prompt tuning, hoặc bổ sung tập mới có các polysemy khó như match, bank, light, Japanese compounds và verb/noun ambiguity.

Search, TTS, WSL và chất lượng hình ảnh
Search: DDG/Bing nên là fallback, không phải nguồn duy nhất
ddgs 9.16.0 tồn tại trên PyPI, phát hành 26 August 2026, MIT, Python >=3.10; bản mới hơn 9.16.1 đã có sau đó. 
 Library hiện mô tả images() dùng backends bing và duckduckgo; nó không phải official API của hai search engines, và project tự ghi disclaimer “educational purposes only”. 
 Release history cũng có fix engine khi upstream thay đổi, một tín hiệu thực tế rằng scraping path cần được coi là brittle. 

Tôi sẽ giữ DDG/Bing vì coverage tốt, nhưng thêm một “licensed source lane”:

Nguồn	Rate limit / điều kiện	License / lưu ý
Openverse	Có rate limiting; anonymous đủ cho use nhẹ, authenticated cao hơn; response trả rate headers	Chỉ index CC/public-domain, nhưng Openverse cảnh báo phải tự verify license từng asset. 
Wikimedia Commons API	Không có một quota cố định phổ quát; phải tuân throttle/backoff và User-Agent policy	Mỗi file có license riêng; cần lưu attribution/license metadata. 
Pixabay	100 requests / 60 s mặc định; API results phải cache 24 h; không permanent hotlink	Pixabay Content License; phải tuân API terms. 
Unsplash	Demo 50 requests/hour, production 1000 requests/hour sau approval; yêu cầu hotlinking và download tracking	Không phù hợp lắm với Content Pack offline vì API terms yêu cầu direct/embed URLs. 

Vì Content Pack là asset offline, Wikimedia/Openverse hợp kiến trúc hơn Unsplash. Pack manifest nên lưu source URL, author, license identifier, license URL, retrieval timestamp và hash.

Offline TTS
gTTS hiện là network dependency, nên CPU-only fallback hoàn chỉnh vẫn chưa thực sự offline. Ba candidate chính:

Piper có local ONNX TTS và voice metadata riêng; tài liệu dự án nhấn mạnh phải kiểm MODEL_CARD của từng voice vì voice license có thể khác. 
 Hiện Piper voice repository có Japanese ja_JP-hi_fi_captain-medium, model file khoảng 76,753,841 bytes và hai speaker IDs. 
 Đây là candidate tốt nhất để benchmark đầu tiên vì model nhỏ và CPU-friendly, nhưng phải audit license voice cụ thể trước redistribution.

Kokoro-82M có Apache-2.0 weights, Japanese support thông qua lang_code='j' + misaki[ja]. 
 Tuy nhiên official voice notes hiện tự chấm Japanese voices khoảng C-/C/C+, nên không nên giả định JA pronunciation quality ngang gTTS; phải làm listening test của người biết tiếng Nhật. 

XTTS-v2 hỗ trợ Japanese trong danh sách 16 languages, nhưng model dùng Coqui Public Model License, nặng hơn đáng kể và nhắm cả voice cloning; với Word Orbit chỉ cần đọc từ/cụm ngắn thì complexity không đáng bằng Piper/Kokoro. 

Vì hard constraint là Japanese phải giữ chất lượng, tôi sẽ không thay gTTS mặc định trước khi offline TTS đạt pronunciation acceptance set riêng.

Text-heavy picks
Lỗi borrow, fragile, quiet, laugh gợi ý candidate pool hoặc query prompt đang cho quá nhiều graphic/poster/text results. Thứ tự sửa nên là: query modifier như "photo" / "person" / concrete scene phrase theo route; reject result metadata chứa logo, text, quote, worksheet, definition; tăng candidate pool chỉ khi search latency chấp nhận được; rồi OCR filter.

PaddleOCR có mobile recognition path và official docs công bố CPU numbers trên Xeon Gold 6248; ONNX Runtime recognition riêng có end-to-end khoảng 4.91 ms trong benchmark đó, nhưng full OCR pipeline có detection và sẽ tốn hơn nhiều. 
 PP-OCRv5 full pipeline benchmark khác báo khoảng 1.31–2.00 s/image trên CPU server tùy resize/config và RAM peak khoảng 2.0–2.2 GB, cho thấy dùng full Paddle pipeline trên laptop yếu có thể quá nặng. 
 Vì vậy tôi ưu tiên RapidOCR/ONNX mobile detector hoặc OCR chỉ chạy trên top-2 candidates, không chạy tất cả ảnh.

RapidOCRLite công bố benchmark 4-vCPU AVX2/AVX-512 khoảng 0.1–0.5 s/page tùy mode/version, nhưng đây là benchmark của dự án RapidOCR trên CPU server-class, không phải i5-10300H. 
 Với Word Orbit, acceptance metric nên là “bao nhiêu text-heavy bad/ok picks được sửa mà không loại nhầm ảnh tốt”, không phải OCR accuracy tổng quát.

Kế hoạch thí nghiệm, quality gate và timing workbook
Tất cả benchmark nên chạy theo hai chế độ: fixed-candidate để đo model/ranker thuần, và live-network để đo trải nghiệm thật. Fixed-candidate phải lưu bốn ảnh candidate hiện tại cho mỗi từ, metadata search và audio inputs để DDG/Bing/gTTS không làm nhiễu so sánh.

Bộ test chất lượng
Baseline do người dùng cung cấp là 52 good / 20 ok / 2 bad / 4 none trên 78 từ. Gate không đổi:

good >= 52;
bad <= 2;
không tăng none do model/runtime error;
Japanese inputs phải parse/route/query thành công;
tất cả output phải pass pack validation;
không fabricate image/audio.
Ngoài score cuối, cần ghi riêng: route exact-match; word-type exact-match; JSON parse success; query semantic pass/fail; ranker top-1 agreement với baseline; rank of human-good image trong top-k; text-heavy count; threshold rejection count; OOM/retry count.

Đối với quantization, A/B order nên là:

FP16 current → GGUF Q8_0 → GGUF Q5_K_M → GGUF Q4_K_M → bitsandbytes NF4.

Nếu Q4 fail quality nhưng Q5 pass, chọn Q5 dù file lớn hơn. Q5_K_M file khoảng 1.47 GB, vẫn nhỏ hơn nhiều so với F16 4.07 GB. 

Đối với smaller model, tuyệt đối không rollout chỉ vì route accuracy tốt. Query outputs phải được đi toàn pipeline đến image quality labels, vì lỗi semantic nhỏ ở query có thể biến thành image bad.

Timing workbook
Cho từng run, workbook nên có timestamps:

docker_start, model_qwen_open, model_qwen_ready, từng qwen_word_start/end, search_start/end, download_start/end, tts_en/ja_start/end, qwen_free, siglip_open/ready, rank_start/end, partial_pack_validated, T5, T20, docker_stop.

Cùng lúc log:

host_available_ram, host_commit, wsl_rss, wsl_cache, process_rss, gpu_used, gpu_free, disk_read_bytes, disk_queue, cpu_util, cpu_temp nếu có, và whether Unity is foreground.

Mỗi profile cần ít nhất cold/warm/repeat sequence. “Cold” phải định nghĩa rõ: Docker stopped, model page cache cold; “warm” là weights vẫn trong OS cache; “pressure” là host memory intentionally constrained nhưng không tới mức làm hệ thống mất phản hồi.

Tại sao reread Qwen có thể thành 117 s
Dữ liệu dự án cho thấy cold NVMe load Qwen chỉ 3 s, nhưng dưới host RAM pressure reread thành 117 s khi VM page cache giữ khoảng 6.8 GB. Cơ chế phù hợp với hiện tượng memory pressure + page cache reclaim + paging/thrash: WSL2 dùng VM memory và swap, còn autoMemoryReclaim=dropCache có thể chủ động bỏ cached pages. Microsoft mô tả dropCache là reclaim cache ngay, gradual reclaim từ từ, còn swap là disk-backed memory khi vượt RAM limit. 

Vì vậy 117 s không nhất thiết là “SSD chậm”; nhiều khả năng là chuỗi page faults, host paging, WSL reclaim và re-read xen kẽ với các process khác. Đây là inference từ log + cơ chế WSL, không phải nguyên nhân đã được trace xác nhận.

Cách tránh nên được test theo thứ tự: giảm model footprint Q4; tránh unload/reload nếu co-resident được; giữ model mmap thay vì materialize duplicate buffers; dùng named volume như hiện tại; không để WSL memory cap ăn sát host; thử autoMemoryReclaim=gradual so với dropCache; hạn chế swap thrash; chạy Windows host memory telemetry. Microsoft xác nhận cả hai reclaim modes tồn tại, nhưng không có nguồn nào đảm bảo gradual sẽ nhanh hơn Word Orbit, nên đây phải là A/B. 

Acceptance test theo hardware tier
Với reference GTX 1650, pass performance nên là T5 thấp hơn baseline 264 s một cách lặp lại, T20 không regress quá mức mà team tự định trước; tôi đề xuất mục tiêu dự án T5 ≤ 180 s, T20 ≤ 380 s cho phase đầu. Đây là proposed targets, không phải benchmark/source.

Với CPU-only 16 GB, pass/fail nên tập trung vào safety trước speed: không OOM, host vẫn responsive, Unity giữ frame-time chấp nhận được khi generation background hoặc generation tự yield, và 20-word job kết thúc không corruption. Timing chỉ ghi để so sánh.

Với 8 GB, generation chỉ được enable nếu runtime probe cho thấy đủ headroom. Nếu không, UX phải báo “generation unavailable on current resources” nhưng vẫn cho học pack có sẵn. Không swap liên tục để “cố chạy” vì đó là cách biến một job chậm thành host thrash.

Rủi ro, phần chưa biết và roadmap
Điều nguồn chứng minh
Qwen3-1.7B và SigLIP2 SO400M đều dùng Apache-2.0. 
 Qwen3-1.7B Q4_K_M có file 1.28 GB, Q8_0 2.17 GB, F16 4.07 GB. 
 GTX 1650 là Turing compute capability 7.5; bitsandbytes current support cho LLM.int8 bắt đầu ở CC 7.5 và NF4/FP4 ở CC 6.0. 
 llama.cpp hỗ trợ CUDA/Vulkan Windows/Linux; Docker Desktop Windows yêu cầu 8 GB RAM; WSL2 có memory, swap, autoMemoryReclaim và sparseVhd controls. 
 Windows 10 standard support đã kết thúc 14 October 2025. 

Điều chưa được chứng minh
Không có nguồn công khai nào chứng minh Qwen3-1.7B Q4_K_M giữ nguyên 52/20/2/4 trên Word Orbit; chỉ 78-word A/B của dự án mới trả lời được. Không có benchmark đáng tin cậy cho VRAM peak khi Qwen Q4 + split SigLIP2 co-resident trên GTX 1650 4 GB. Không có benchmark CPU-only trực tiếp cho Word Orbit trên dual-core/no-AVX2, Intel UHD hoặc AMD iGPU. Các T5/T20 mới trong báo cáo là ước lượng, không phải kết quả chạy.

Tương tự, MobileCLIP2 có benchmark rất mạnh nhưng trên hardware khác; không chứng minh sẽ giữ top-1 của Word Orbit. 
 Kokoro có JA voices nhưng official voice notes tự đánh giá chất lượng Japanese khá thấp ở một số voice, nên không thể tuyên bố thay gTTS an toàn trước listening test. 

Roadmap ưu tiên cho đồ án đại học
P0 — khoảng 1 ngày công, lợi ích cao: thêm instrument đầy đủ, fixed-candidate harness, JSON schema; chạy GGUF Q8_0/Q5_K_M/Q4_K_M trên 78 từ. Nếu Q4 pass quality, đo peak VRAM/RAM.

P1 — khoảng 1 ngày công: thử co-resident Q4 + SigLIP vision FP16. Nếu pass memory và quality, đây là default reference profile. Nếu OOM hoặc quality fail, rollback tự động.

P2 — dưới 1 ngày công: implement first-batch flush như fallback. Đây là cách nhanh nhất để hạ T5 mà không cần đổi model semantics.

P3 — khoảng 1 ngày công: batch SigLIP candidates + text embedding cache + FP16 A/B. Không đổi ranker trước khi có top-1 comparison.

P4 — khoảng 1–2 ngày công: cache verified assets với key gồm source_word + source_language + normalized_vi_sense + optional_context + pipeline_version. Với match, nghĩa “que diêm” và “trận đấu” phải là hai keys khác nhau. Cache entry phải có asset hash, query, source URL, license, attribution, model versions và validation result.

P5 — khoảng 1 ngày công: teacher-to-student pack export/import. Đây có thể là optimization mạnh nhất cho laptop yếu: máy học sinh không cần generation nếu giáo viên đã tạo pack. Starter pack offline chỉ nên chứa asset có quyền redistribution rõ và attribution đầy đủ.

P6 — khoảng 2–5 ngày công: native Windows worker proof-of-concept bằng llama.cpp binary + ONNX/OpenVINO ranker. Chỉ tiếp tục nếu 8 GB/CPU-only benchmark cho thấy cải thiện thật so với Docker; không rewrite pipeline nếu Docker đã đủ.

P7 — sau khi core ổn: thử Qwen3-0.6B, Qwen2.5-1.5B-Instruct, SigLIP2-base, MobileCLIP2, offline TTS và OCR. Mỗi candidate chỉ được rollout nếu vượt đúng quality gate; model nhỏ hơn không được trở thành default chỉ vì nhanh hơn.

Kiến trúc đích vì vậy nên là một pipeline duy nhất với nhiều execution profiles, không phải nhiều phiên bản logic. Trên máy mạnh, Qwen Q4 và SigLIP vision có thể cùng resident; trên GTX 1650 nếu không co-resident thì first-batch swap; trên 16 GB CPU-only dùng GGUF/ONNX tuần tự; trên 8 GB chỉ generate khi runtime probe cho phép; trên 4 GB RAM hoặc no-AVX2 thì player-only. Điều này giữ nguyên nguyên tắc quan trọng nhất của Word Orbit: phần cứng yếu làm generation chậm hoặc không khả dụng, nhưng không làm chất lượng Content Pack thấp hơn.
</pasted_content id="7b9f">
