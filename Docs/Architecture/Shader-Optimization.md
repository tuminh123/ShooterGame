# Tối ưu shader và material hiệu ứng skill

> **Trạng thái:** ✅ Hiện hành · Áp dụng và đo: 2026-11-30 · Pipeline: Built-in, Linear color space, Android API 22+.

Tài liệu ghi lại cách tối ưu hai shader hiệu ứng skill (`SkillRing`, `SkillBeam`): đã làm gì, lý do, số đo trước/sau,
những giới hạn còn lại và các nguyên tắc chung để áp dụng cho shader/material mới.

## 1. Phạm vi

| Shader | Dùng cho | C# điều khiển | Prefab / material |
|---|---|---|---|
| `Vfx/Shaders/SkillRing.shader` | Vùng tròn: bẫy/vùng trên đất (Zone), báo trước đòn (Telegraph), vòng sóng (Shockwave) | `Scripts/Combat/Skills/Behaviours/SkillAreaVisual.cs` (gọi từ `SlashSkill`, `StrikeSkill`, `ZoneSystem`) | `Vfx/Prefabs/Areas/SkillCircle.prefab` · `Vfx/Materials/SkillRing_Zone.mat`, `SkillRing_Telegraph.mat`, `SkillRing_Shockwave.mat` |
| `Vfx/Shaders/SkillBeam.shader` | Sét, chuỗi sét, laser, tia giật | `Scripts/Combat/Vfx/SkillLineVisual.cs` (gọi từ `CombatVfx.SpawnLine`, `ChainBeamSkills`) | `Vfx/Prefabs/Areas/SkillLine.prefab` · `Vfx/Materials/SkillBeam.mat` |
| Texture | Vòng năng lượng, mây nhiễu | — | `Vfx/Textures/SkillShockRing.png` (512), `SkillNoise.png` (128) |
| Warmup | Biên dịch sẵn shader lúc Loading | `Scripts/Game/GamePrewarm.cs` | `Vfx/Shaders/SkillShaders.shadervariants` (gán ở `CombatAssets.asset` → Shader Warmup) |

## 2. Kết quả đo

Cảnh đo: trong trận, quái đã dọn, đóng băng thời gian; **20 bẫy + 6 vòng sóng + 6 báo đòn + 10 tia**. Đo bằng
`UnityStats` trong cùng một khung hình: bật rồi tắt riêng renderer của hiệu ứng, lấy chênh lệch (loại bỏ phần cảnh nền).

| Chỉ số do hiệu ứng gây ra | Trước | Sau | Thay đổi |
|---|---|---|---|
| Batch | +33 | **+4** | −88% |
| SetPass call | +33 | **+4** | −88% |
| 32 vùng tròn | 32 lệnh vẽ riêng | **3 batch instancing** (mỗi kiểu một batch) | |
| 10 tia | 1 batch (dynamic batching, đã gộp từ trước) | 1 batch | giữ nguyên |
| Diện tích tô của mỗi vùng Zone/Telegraph | quad 4,00 | đa giác 32 cạnh 3,15 | **−21% pixel** |
| Diện tích tô của mỗi vòng sóng | quad 4,00 | vành khuyên 2,36 | **−41% pixel** |
| Tam giác | 2 / vùng | 32 (đĩa) / 96 (vành khuyên) | tăng, nhưng đỉnh rẻ hơn rất nhiều so với pixel trên GPU di động |

Hình ảnh trước và sau giống nhau (đã so ảnh chụp cùng cảnh).

Số đo lấy trong Editor (máy đang thiếu RAM). Thời gian GPU thật cần đo trên thiết bị Android bằng Profiler.

## 3. Đã làm gì, vì sao

### 3.1 Material dùng chung + MaterialPropertyBlock (đã có từ lần dựng shader)
- **Trước:** mỗi vùng tròn / mỗi tia `new Material(...)` trong code, nên không gộp batch được và phải tự hủy.
- **Nay:** một material cho mỗi loại, tham số riêng (màu, tiến độ, độ dày, lệch pha) đặt bằng `MaterialPropertyBlock`.
- **Tránh:** `renderer.material` lúc chạy, vì nó âm thầm nhân bản material.

### 3.2 GPU Instancing cho `SkillRing`
- `#pragma multi_compile_instancing`; `_Color`, `_Params` nằm trong `UNITY_INSTANCING_BUFFER`; material bật
  *Enable GPU Instancing*.
- **Vì sao:** trên Built-in, renderer có MaterialPropertyBlock riêng thì **không** dynamic batching được. Instancing cho phép
  mỗi vùng giữ tham số riêng mà các vùng cùng mesh + material vẫn vẽ trong **một** draw call.
- Instancing cần OpenGL ES 3.0 trở lên. Máy chỉ có GLES 2.0 tự quay về vẽ từng cái (vẫn đúng hình).

### 3.3 Tách kiểu vùng thành biến thể keyword
- `[KeywordEnum(Zone, Telegraph, Shockwave)] _Style` + `#pragma shader_feature_local _STYLE_ZONE _STYLE_TELEGRAPH _STYLE_SHOCKWAVE`.
- Ba material, mỗi cái bật một keyword. `SkillAreaVisual.SetStyle` đổi `sharedMaterial` (và mesh) theo kiểu, chỉ khi kiểu
  thật sự đổi.
- **Vì sao:** trước đây là `if (style …)` trong fragment. GPU Mali/Adreno đời cũ thường **chạy hết mọi nhánh** rồi mới chọn,
  nên mỗi pixel trả giá cho cả 3 kiểu. Giờ mỗi biến thể chỉ chứa code của kiểu đó.
- `shader_feature` (không phải `multi_compile`) nên build chỉ giữ biến thể có material dùng. Material nằm trong prefab nên
  cả 3 biến thể đều được đưa vào build.

### 3.4 Đưa phép tính tuyến tính sang vertex shader
- `SkillRing`: UV xoay của vòng năng lượng (`sincos`), hai UV mây trôi, bán kính sóng nhỏ, thời gian. `SkillBeam`: UV nhiễu
  chạy dọc tia.
- **Vì sao:** các phép này tuyến tính theo vị trí nên nội suy giữa các đỉnh vẫn cho kết quả đúng. Tính ở 33–97 đỉnh thay vì
  hàng chục nghìn pixel. Fragment đọc texture bằng UV nội suy sẵn, không phải *dependent texture read* (chậm trên GPU cũ).

### 3.5 Bỏ lệnh đắt khỏi fragment
- Zone và Shockwave không còn `atan2`, `sin`, `cos`. `atan2` chỉ còn ở Telegraph (viền đứt khúc cần góc).
- `pow(r, 6)` thành `r2 * r2 * r2`; `pow(h, 1.5)` thành `h * sqrt(h)`.
- Sóng sin dùng làm "nhiễu" trong vòng sóng được thay bằng hằng số (texture vòng năng lượng đã đủ chi tiết).

### 3.6 Độ chính xác `half`
- Màu, alpha, bán kính, các hệ số trong fragment dùng `half`. GPU di động chạy `half` nhanh hơn và tốn ít thanh ghi hơn.
- Giữ `float` cho vị trí và độ dài trước khi chia (`outerR`) để mép không răng cưa.

### 3.7 Mesh sát hình (giảm overdraw)
- `SkillAreaVisual.BuildRingMesh`: đa giác 32 cạnh **bao ngoài** hình tròn (đỉnh ở `1/cos(π/n)` để cạnh không cắt vào hình)
  cho Zone/Telegraph; vành khuyên 48 cạnh (trong 0,5 → ngoài) cho Shockwave. Hai mesh tạo một lần, dùng chung (static).
- **Vì sao:** hiệu ứng trong suốt trên di động bị giới hạn bởi **fill-rate** (số pixel phải tô và trộn), không phải số
  tam giác. Quad vuông tô cả 4 góc trống. Vòng sóng còn tô cả phần ruột rỗng.
- Ruột vòng sóng bỏ đi an toàn: texture vòng năng lượng bắt đầu từ khoảng 0,6 bán kính, đuôi mờ `r^6 × 0,45` dưới 0,5
  nhỏ hơn 1%.

### 3.8 Texture 1 kênh
- `SkillShockRing.png`, `SkillNoise.png` import dạng **Single Channel (Red)**, không sRGB, không mipmap, nén.
- **Lưu ý:** trên Android với **ASTC** (định dạng đang dùng) không có kiểu nén 1 kênh, nên dung lượng **không giảm** (vòng
  512 ≈ 231 KB, nhiễu 128 ≈ 8 KB). Có lợi trên PC (BC4) và ETC2 (EAC R11): cùng dung lượng nhưng chất lượng xám tốt hơn.
  Không đổi sang R8 không nén vì sẽ **to hơn** ASTC.

### 3.9 Warmup shader lúc Loading
- `ShaderVariantCollection` gồm 7 biến thể: SkillRing × 3 kiểu × (có/không instancing) + SkillBeam.
- `GamePrewarm.PrewarmAsync` gọi `WarmUp()` sau khi lập kế hoạch pool.
- **Vì sao:** trên điện thoại, driver biên dịch shader ở **lần vẽ đầu tiên**. Nếu không warmup, lần đầu boss đánh hoặc lần
  đầu có sét sẽ khựng một nhịp giữa trận. Warmup dời chi phí này vào màn Loading.
- Thêm shader hiệu ứng mới thì nhớ thêm biến thể vào `SkillShaders.shadervariants`.

## 4. Những điều đã đúng từ đầu (giữ nguyên)

- Không `discard`/`clip`: giữ early-Z và không làm chậm GPU dạng tile.
- Không ánh sáng, `ZWrite Off`, `Cull Off`, một blend mode (premultiplied `One OneMinusSrcAlpha`) cho mọi hiệu ứng.
- "Phát sáng" giả bằng cách giảm kênh alpha (`_Glow`) thay vì bật Bloom (Built-in không có bloom rẻ).
- Viền tối (`_Outline`) vẽ cùng pass, không thêm draw call.
- `SkillLineVisual`: không tạo material khi đã gán `lineMaterial`; mảng độ lệch gấp khúc tạo một lần, không cấp phát mỗi
  frame; dời hai đầu tia không random lại hình.

## 5. Giới hạn còn lại

| Giới hạn | Ảnh hưởng | Khi nào cần xử lý |
|---|---|---|
| Tia sét là LineRenderer riêng, dynamic batching chỉ gộp khi mesh nhỏ (≤ 300 đỉnh) | Tia rất dài với nhiều điểm có thể không gộp | Khi có skill bắn hàng chục tia cùng lúc |
| `fwidth` (khử răng cưa mép) cần đạo hàm | GLES 2.0 cần extension, hầu hết máy đều có | Chỉ khi hỗ trợ máy rất cũ |
| Instancing không chạy trên GLES 2.0 | Quay về vẽ từng cái | Chấp nhận được |
| Overdraw của nhiều vùng chồng nhau | Vẫn là chi phí chính khi đầy màn hình | Giới hạn số vùng đồng thời trong data skill, hoặc giảm bán kính |

## 6. Nguyên tắc chung cho shader/material mới (game 2D di động)

1. **Một material dùng chung** cho mỗi loại hiệu ứng. Tham số riêng: MaterialPropertyBlock + GPU Instancing, hoặc màu đỉnh
   (LineRenderer, SpriteRenderer) để dynamic batching gộp. Không `renderer.material`, không `new Material` mỗi object.
2. **Fill-rate là chi phí chính:** mesh sát hình cần vẽ (Sprite *Mesh Type: Tight*, đa giác, vành khuyên), tránh quad lớn
   mà phần lớn trong suốt, giới hạn số hiệu ứng cùng lúc (`CombatVfx` đã có giới hạn).
3. **Fragment ngắn:** phép tính tuyến tính đưa lên vertex; tránh `atan2/pow/sin/cos/exp` ở fragment (dùng phép nhân,
   texture tra cứu); `half` cho màu và hệ số.
4. **Không rẽ nhánh theo tham số trong fragment:** tách biến thể bằng `shader_feature_local` + material riêng.
5. **Không `discard`/`clip`**, một blend mode, không đổi render state giữa các hiệu ứng nếu không cần.
6. **Texture:** nhỏ nhất đủ nét, nén (ASTC trên Android), không mipmap cho hiệu ứng 2D không thu nhỏ nhiều, wrap Clamp
   cho hình đơn và Repeat cho nhiễu lặp. Mask xám dùng Single Channel.
7. **Warmup:** thêm biến thể vào `ShaderVariantCollection` để không khựng lần đầu dùng.
8. **Đo trước và sau:** Frame Debugger (draw call, batch, lý do không gộp), Scene view → *Overdraw*, `UnityStats` (bật/tắt
   hiệu ứng trong cùng khung hình như mục 2), Profiler GPU trên máy thật.

## 7. Cách đo lại

1. Vào trận, dọn quái, `Time.timeScale = 0`.
2. Đặt bộ hiệu ứng cố định (20 Zone, 6 Shockwave, 6 Telegraph, 10 tia).
3. Đọc `UnityStats.batches / drawCalls / setPassCalls / instancedBatches`, rồi tắt renderer của `SkillAreaVisual` và
   `SkillLineVisual`, đọc lại. Chênh lệch là chi phí của hiệu ứng.
4. Kiểm tra hình bằng ảnh chụp cùng cảnh trước và sau.
