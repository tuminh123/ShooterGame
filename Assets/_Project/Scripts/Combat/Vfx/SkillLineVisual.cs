using UnityEngine;

/// <summary>
/// Tia sáng vẽ bằng LineRenderer (sét nảy, tia laser, tia giật của vùng băng): đường gấp khúc đổi hình liên tục, chớp
/// sáng tối, mờ dần khi hết thời gian.
/// </summary>
/// <remarks>
/// Prefab gán material shader SkillBeam (lõi trắng + quầng màu, dùng chung cho mọi tia nên gộp batch được); để trống thì
/// dùng Sprites/Default như cũ. Được pool tái sử dụng; <see cref="CombatVfx"/> thuê, đếm thời gian và trả về. Tia kéo dài
/// (Beam) giữ tham chiếu kèm <see cref="Version"/> để cập nhật điểm đầu/cuối mỗi frame và biết khi nào visual đã bị thu hồi.
/// </remarks>
public sealed class SkillLineVisual : MonoBehaviour
{
    #region Settings

    [Tooltip("Material shader SkillBeam (lõi sáng + quầng). Để trống = đường phẳng Sprites/Default.")]
    [SerializeField] private Material lineMaterial;
    [Tooltip("Số điểm của tia; nhiều hơn thì gấp khúc mịn hơn. Tối thiểu 2 (đường thẳng).")]
    [SerializeField, Range(2, 24)] private int points = 10;
    [Tooltip("Số giây giữa hai lần đổi hình gấp khúc (tạo cảm giác điện chạy).")]
    [SerializeField, Min(0.01f)] private float jitterInterval = 0.05f;
    [Tooltip("Biên độ gấp khúc tối đa theo world unit, ứng với Jagged = 1.")]
    [SerializeField, Min(0f)] private float jaggedAmplitude = 0.07f;
    [Tooltip("Shader vẽ quầng trong bề rộng tia nên bề rộng thật = bề rộng skill yêu cầu × hệ số này.")]
    [SerializeField, Min(1f)] private float widthScale = 3f;

    #endregion

    #region State

    private LineRenderer line;
    private Material ownMaterial; // Chỉ có khi không gán Line Material (đường phẳng cũ).
    private Color color;
    private float duration, remaining;
    private Vector3 from, to;
    private float jagged; // 0 = thẳng tắp, 1 = sét gấp mạnh.
    private float jitterTimer;
    private float flicker = 1f;
    private float[] offsets; // Độ lệch -1..1 của từng điểm giữa; chỉ đổi theo nhịp, nên dời hai đầu không làm tia giật thêm.

    /// <summary>Tăng mỗi lượt thuê: tham chiếu cũ so version để không sửa visual đã sang lượt khác.</summary>
    public int Version { get; private set; }

    #endregion

    #region Setup

    private void Awake() => EnsureLine();

    private void EnsureLine()
    {
        if (line != null) return;
        line = gameObject.GetComponent<LineRenderer>();
        if (line == null) line = gameObject.AddComponent<LineRenderer>();
        if (lineMaterial != null) line.sharedMaterial = lineMaterial;
        else
        {
            ownMaterial = new Material(Shader.Find("Sprites/Default"));
            line.sharedMaterial = ownMaterial;
        }
        line.positionCount = lineMaterial != null ? Mathf.Max(2, points) : 2;
        offsets = new float[line.positionCount];
        line.useWorldSpace = true;
        // Đầu bo tròn có UV không theo bề rộng nên shader vẽ thành dấu "+" ở chỗ nối các đoạn sét: bỏ khi dùng shader.
        line.numCapVertices = lineMaterial != null ? 0 : 2;
        line.textureMode = LineTextureMode.Stretch; // uv.y chạy ngang bề rộng: shader dựa vào đó để vẽ lõi/quầng.
        line.sortingOrder = 4; // Trên nhân vật.
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }

    #endregion

    #region Playback

    /// <summary>
    /// Bắt đầu lượt hiển thị: nối hai điểm, mờ dần trong <paramref name="seconds"/> giây.
    /// <paramref name="jaggedness"/> 0..1: 0 thẳng tắp (laser ổn định), 1 sét gấp khúc mạnh.
    /// </summary>
    internal void Show(Vector3 start, Vector3 end, Color lineColor, float width, float seconds, float jaggedness)
    {
        EnsureLine();
        Version++;
        color = lineColor;
        jagged = Mathf.Clamp01(jaggedness);
        duration = remaining = Mathf.Max(0.01f, seconds);
        float scale = lineMaterial != null ? widthScale : 1f;
        line.startWidth = line.endWidth = width * scale;
        jitterTimer = jitterInterval;
        flicker = 1f;
        Reshape();
        SetPoints(start, end);
        Apply(1f);
    }

    /// <summary>Dời hai đầu (tia bám theo chủ). Hình gấp khúc giữ nguyên tới lần đổi kế tiếp.</summary>
    public void SetPoints(Vector3 start, Vector3 end)
    {
        from = new Vector3(start.x, start.y, 0f);
        to = new Vector3(end.x, end.y, 0f);
        Rebuild();
    }

    /// <summary>Giữ visual thêm <paramref name="seconds"/> giây ở độ sáng đầy (tia đang bắn).</summary>
    public void Hold(float seconds)
    {
        remaining = duration = Mathf.Max(remaining, seconds);
        Apply(1f);
    }

    /// <summary>Trừ thời gian, đổi hình gấp khúc theo nhịp; trả true khi đã mờ hết (CombatVfx trả về pool).</summary>
    internal bool Advance(float deltaTime)
    {
        remaining -= deltaTime;
        if (remaining <= 0f) return true;
        jitterTimer -= deltaTime;
        if (jitterTimer <= 0f)
        {
            jitterTimer = jitterInterval;
            flicker = Random.Range(0.7f, 1f); // Chớp sáng tối mỗi lần đổi hình.
            Reshape();
            Rebuild();
        }
        Apply(remaining / duration);
        return false;
    }

    // Hình gấp khúc mới: random độ lệch cho từng điểm giữa (không cấp phát, mảng tạo một lần).
    private void Reshape()
    {
        for (int i = 0; i < offsets.Length; i++) offsets[i] = Random.Range(-1f, 1f);
    }

    // Điểm giữa lệch vuông góc với thân tia; hai đầu giữ nguyên để tia luôn chạm đúng mục tiêu. Biên độ mỏng dần về
    // hai đầu (sin) và không quá 20% chiều dài, để tia ngắn không bị xoắn rối.
    private void Rebuild()
    {
        int count = line.positionCount;
        if (count <= 2)
        {
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            return;
        }
        Vector3 axis = to - from;
        float length = axis.magnitude;
        Vector3 normal = length > 0.0001f ? new Vector3(-axis.y, axis.x, 0f) / length : Vector3.zero;
        float amplitude = Mathf.Min(jaggedAmplitude * jagged, length * 0.2f);
        line.SetPosition(0, from);
        for (int i = 1; i < count - 1; i++)
        {
            float t = i / (float)(count - 1);
            float envelope = Mathf.Sin(t * Mathf.PI);
            line.SetPosition(i, from + axis * t + normal * (offsets[i] * amplitude * envelope));
        }
        line.SetPosition(count - 1, to);
    }

    private void Apply(float alpha)
    {
        Color faded = new Color(color.r, color.g, color.b, color.a * alpha * flicker);
        line.startColor = line.endColor = faded;
    }

    #endregion

    #region Cleanup

    private void OnDestroy()
    {
        if (ownMaterial != null) Destroy(ownMaterial);
    }

    #endregion
}
