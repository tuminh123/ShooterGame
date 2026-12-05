using Lofelt.NiceVibrations;
using UnityEngine;

/// <summary>
/// Rung máy theo <see cref="HapticStyle"/> qua thư viện Nice Vibrations (<c>Assets/Feel/NiceVibrations</c>).
/// Do <see cref="AudioManager"/> tạo và gọi khi phát id loại Haptic.
/// </summary>
/// <remarks>
/// Đây là lớp <b>duy nhất</b> biết tới Nice Vibrations: đổi thư viện rung chỉ sửa file này, data và nơi gọi giữ nguyên.
/// Thư viện lo phần riêng nền tảng:
/// <list type="bullet">
/// <item>iOS: rung hệ thống (Taptic Engine) — Light/Medium/Heavy là impact, Success/Error là notification.</item>
/// <item>Android: máy đủ mạnh phát clip rung mô phỏng iOS; máy yếu bật/tắt motor theo nhịp tương tự.</item>
/// <item>Editor/PC: rung tay cầm nếu có, không thì không làm gì.</item>
/// </list>
/// Lý do không dùng <see cref="Handheld.Vibrate"/> như trước: hàm đó rung dài cố định (~0.4–1 giây) và iOS chỉ có mỗi kiểu ấy,
/// nên rung nhẹ khi trúng đòn hay rung báo lỗi đều không làm được.
/// </remarks>
public sealed class HapticDevice
{
    private readonly bool log;

    /// <summary>Khởi tạo thư viện ngay lúc vào game, để lần rung đầu tiên không bị trễ vì nạp native.</summary>
    /// <param name="log">Ghi log mỗi lần rung (dùng để test luồng gọi trong Editor, nơi không có máy rung).</param>
    public HapticDevice(bool log)
    {
        this.log = log;
        HapticController.Init();
    }

    /// <summary>Rung một lần theo <paramref name="style"/> (bắn rồi quên, không cần dừng).</summary>
    public void Vibrate(HapticStyle style)
    {
        if (log) GameLog.Info($"[Audio] Haptic {style}");
        HapticPatterns.PlayPreset(ToPreset(style));
    }

    // Enum của game không phụ thuộc thư viện; đổi sang preset của Nice Vibrations ở đúng một chỗ này.
    private static HapticPatterns.PresetType ToPreset(HapticStyle style)
    {
        switch (style)
        {
            case HapticStyle.Light: return HapticPatterns.PresetType.LightImpact;
            case HapticStyle.Medium: return HapticPatterns.PresetType.MediumImpact;
            case HapticStyle.Heavy: return HapticPatterns.PresetType.HeavyImpact;
            case HapticStyle.Success: return HapticPatterns.PresetType.Success;
            case HapticStyle.Error: return HapticPatterns.PresetType.Failure;
            default: return HapticPatterns.PresetType.None;
        }
    }
}
