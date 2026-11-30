# Lỗi đã biết

Hiện không còn lỗi nào chưa tìm ra nguyên nhân.

## Đã giải quyết

### "Đứng input" khi bấm Claim trên thẻ Mission (giải quyết 2026-11-30)

**Triệu chứng cũ:** bấm Claim trên thẻ nhiệm vụ thì popup nhận thưởng như **chưa hiện**, màn hình không nhận chạm (kể cả
Back), nhưng tween vẫn chạy; vào lại game thì nhiệm vụ đã nhận.

**Nguyên nhân:** popup **đã hiện** nhưng trông như không. Project dùng **Linear color space**, nên lớp nền
`RewardReveal/Dimmer` đen alpha 0.85 chỉ làm màn phía sau tối còn ~42% độ sáng (Gamma sẽ là 15%). Màn Mission phía sau
vẫn rõ, nhìn như popup bị Mission đè lên. `Dimmer` phủ toàn màn chặn mọi chạm vào Mission/Back, và ở pha chờ (Waiting) chạm
nền không làm gì, chỉ nút Claim vàng của popup mới đóng được, nên người chơi tưởng game bị đứng.

**Đã kiểm chứng (Play Mode):** tô `Dimmer` đỏ đặc thì phủ kín Mission (thứ tự vẽ đúng); ép `overrideSorting` cho các Canvas
không đổi hình; tắt `Dimmer` thì Mission sáng hẳn lên.

**Đã sửa:** alpha `Dimmer` của `RewardReveal` và `GachaChest` 0.85 → 0.97 (màn sau còn ~20% độ sáng).

**Lưu ý khi làm lớp tối mới:** với Linear color space, muốn tối như alpha `a` của Gamma thì dùng
`1 − (1 − a)^2.2` (0.85 → ~0.985).

Code liên quan: `UI/Mission/RewardRevealView.cs`; object `UI/Canvas/Layer_Popups/Popup/RewardReveal/Dimmer`.
