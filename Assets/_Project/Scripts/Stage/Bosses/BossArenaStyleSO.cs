using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kiểu hình của tường đấu trường Boss: khối đá xếp dọc 4 cạnh, dải nền (dung nham, băng…) lót dưới chân tường,
/// rào năng lượng mảnh ở mép trong và nhịp trồi lên khi Boss xuất hiện. Chỉ là hình; ranh giới thật do Simulation khóa.
/// </summary>
/// <remarks>Mỗi map dùng một asset riêng (dung nham cho sa mạc, băng cho tuyết…), gán trong <see cref="BossSpawnDataSO"/>.</remarks>
[CreateAssetMenu(fileName = "BossArenaStyle", menuName = "Shooter Game/Enemy/Boss Arena Style")]
public sealed class BossArenaStyleSO : ScriptableObject
{
    #region Wall

    [Header("Tường đá")]
    [Tooltip("Sprite khối đá; mỗi khối chọn ngẫu nhiên (theo seed cố định nên lần nào cũng xếp giống nhau).")]
    [SerializeField] private Sprite[] wallSprites = Array.Empty<Sprite>();
    [Tooltip("Cạnh dài nhất của mỗi khối đá theo world unit (nhân vật cao ~0.3).")]
    [SerializeField, Min(0.05f)] private float wallSize = 0.42f;
    [Tooltip("Khoảng cách giữa tâm hai khối liền nhau; nhỏ hơn Wall Size để các khối chồng nhẹ lên nhau thành bức tường kín.")]
    [SerializeField, Min(0.05f)] private float wallSpacing = 0.32f;
    [Tooltip("Độ lệch kích thước ngẫu nhiên ±, theo tỉ lệ (0.2 = ±20%).")]
    [SerializeField, Range(0f, 0.5f)] private float sizeJitter = 0.2f;
    [Tooltip("Đẩy khối đá ra ngoài mép đấu trường, theo tỉ lệ Wall Size, để nhân vật đứng sát mép không bị đá che.")]
    [SerializeField, Range(0f, 1f)] private float wallOutset = 0.45f;

    #endregion

    #region Ground

    [Header("Dải nền dưới chân tường")]
    [Tooltip("Sprite lót dọc mép đấu trường (vệt nứt dung nham, băng…). Để trống = không lót.")]
    [SerializeField] private Sprite[] groundSprites = Array.Empty<Sprite>();
    [Tooltip("Bề ngang mỗi mảng nền theo world unit.")]
    [SerializeField, Min(0.05f)] private float groundSize = 0.8f;
    [Tooltip("Khoảng cách giữa tâm hai mảng nền liền nhau.")]
    [SerializeField, Min(0.05f)] private float groundSpacing = 0.55f;

    #endregion

    #region Barrier

    [Header("Rào năng lượng")]
    [Tooltip("Màu lõi của rào ở mép trong đấu trường; alpha = độ sáng tối đa của nhịp.")]
    [SerializeField] private Color barrierColor = new Color(1f, 0.4f, 0.15f, 0.95f);
    [Tooltip("Độ dày lõi rào (world unit).")]
    [SerializeField, Min(0.005f)] private float barrierWidth = 0.025f;
    [Tooltip("Độ dày quầng sáng quanh lõi (world unit).")]
    [SerializeField, Min(0.005f)] private float glowWidth = 0.12f;
    [Tooltip("Số giây của một nhịp sáng → tối.")]
    [SerializeField, Min(0.1f)] private float pulsePeriod = 1.1f;

    #endregion

    #region Appear

    [Header("Xuất hiện")]
    [Tooltip("Số giây mỗi khối đá trồi lên.")]
    [SerializeField, Min(0.01f)] private float riseDuration = 0.3f;
    [Tooltip("Tổng thời gian lan quanh đấu trường: khối đầu trồi ngay, khối cuối trồi sau chừng này giây.")]
    [SerializeField, Min(0f)] private float riseSpread = 0.6f;

    #endregion

    #region Read-only Data

    public IReadOnlyList<Sprite> WallSprites => wallSprites;
    public float WallSize => wallSize;
    public float WallSpacing => wallSpacing;
    public float SizeJitter => sizeJitter;
    public float WallOutset => wallOutset;
    public IReadOnlyList<Sprite> GroundSprites => groundSprites;
    public float GroundSize => groundSize;
    public float GroundSpacing => groundSpacing;
    public Color BarrierColor => barrierColor;
    public float BarrierWidth => barrierWidth;
    public float GlowWidth => glowWidth;
    public float PulsePeriod => pulsePeriod;
    public float RiseDuration => riseDuration;
    public float RiseSpread => riseSpread;

    #endregion

    #region Validation

    /// <summary>Cần ít nhất một sprite đá và không có phần tử trống.</summary>
    public void Validate()
    {
        if (wallSprites == null || wallSprites.Length == 0 || groundSprites == null)
            throw new InvalidOperationException(name + ": Boss Arena Style cần ít nhất một sprite đá.");
        foreach (Sprite sprite in wallSprites)
            if (sprite == null) throw new InvalidOperationException(name + ": danh sách sprite đá có phần tử trống.");
        foreach (Sprite sprite in groundSprites)
            if (sprite == null) throw new InvalidOperationException(name + ": danh sách sprite nền có phần tử trống.");
    }

    #endregion
}
