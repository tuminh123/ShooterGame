using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

/// <summary>
/// Phần hình của đấu trường Boss: khối đá dọc 4 cạnh, dải nền lót dưới chân tường và rào năng lượng nhấp nháy ở mép trong.
/// Đá trồi lên lần lượt quanh đấu trường khi Boss xuất hiện. Do <see cref="BossArena"/> sở hữu; chỉ là hình.
/// </summary>
/// <remarks>
/// Tạo một lần khi Boss xuất hiện và hủy khi hết trận (khoảng 100 object, mỗi trận một lần, không ở đường nóng), nên dựng
/// trực tiếp thay vì qua pool. Vị trí dùng seed cố định: đấu trường cùng kích thước luôn xếp giống nhau.
/// </remarks>
internal sealed class BossArenaVisual
{
    #region State

    private const int GroundOrder = -2; // Dưới vùng skill (-1) và nhân vật.
    private const int WallOrder = 0;    // Dưới phần thân nhân vật (1–10): nhân vật đứng sát mép vẽ đè lên đá.
    private const int BarrierOrder = -1;

    private GameObject root;
    private Material barrierMaterial;
    private LineRenderer core, glow;
    private Color barrierColor;
    private readonly List<Transform> animated = new List<Transform>();

    #endregion

    #region Build

    /// <summary>Dựng tường quanh hình chữ nhật <paramref name="center"/>/<paramref name="size"/> theo <paramref name="style"/>.</summary>
    public void Build(Vector2 center, Vector2 size, BossArenaStyleSO style)
    {
        Clear();
        style.Validate();
        root = new GameObject("Boss Arena");
        var random = new System.Random(Mathf.RoundToInt(size.x * 1000f) ^ Mathf.RoundToInt(size.y * 7919f));
        Vector2 half = size * 0.5f;
        Vector2[] corners = { center + new Vector2(-half.x, -half.y), center + new Vector2(-half.x, half.y),
            center + new Vector2(half.x, half.y), center + new Vector2(half.x, -half.y) };
        float perimeter = 2f * (size.x + size.y);

        if (style.GroundSprites.Count > 0)
            PlaceAlongEdges(corners, center, style.GroundSpacing, 0f, perimeter, style.RiseSpread * 0.5f,
                (position, along) => AddGround(position, style, random, along));
        PlaceAlongEdges(corners, center, style.WallSpacing, style.WallSize * style.WallOutset, perimeter, style.RiseSpread,
            (position, along) => AddRock(position, style, random, along));
        AddBarrier(corners, style);
    }

    // Rải điểm cách đều dọc 4 cạnh (bỏ điểm cuối mỗi cạnh để góc không bị trùng). `outset` đẩy điểm ra xa tâm.
    // `along` (0..1) là vị trí trên chu vi, dùng làm độ trễ trồi lên để tường lan quanh đấu trường.
    private static void PlaceAlongEdges(Vector2[] corners, Vector2 center, float spacing, float outset, float perimeter,
        float spread, System.Action<Vector2, float> place)
    {
        float travelled = 0f;
        for (int edge = 0; edge < 4; edge++)
        {
            Vector2 from = corners[edge], to = corners[(edge + 1) % 4];
            float length = Vector2.Distance(from, to);
            int count = Mathf.Max(1, Mathf.CeilToInt(length / spacing));
            Vector2 normal = ((from + to) * 0.5f - center).normalized;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                Vector2 point = Vector2.Lerp(from, to, t) + normal * outset;
                place(point, spread * (travelled + t * length) / perimeter);
            }
            travelled += length;
        }
    }

    private void AddRock(Vector2 position, BossArenaStyleSO style, System.Random random, float delay)
    {
        Sprite sprite = style.WallSprites[random.Next(style.WallSprites.Count)];
        float jitter = 1f + ((float)random.NextDouble() * 2f - 1f) * style.SizeJitter;
        // Theo cạnh dài nhất: khối đá cao/nhọn không bị phóng to hơn hẳn khối thấp.
        Vector3 bounds = sprite.bounds.size;
        float scale = style.WallSize * jitter / Mathf.Max(0.01f, Mathf.Max(bounds.x, bounds.y));
        SpriteRenderer renderer = AddSprite("Rock", sprite, position, WallOrder, random.Next(2) == 0);
        Rise(renderer.transform, scale, style.RiseDuration, delay, Ease.OutBack);
    }

    private void AddGround(Vector2 position, BossArenaStyleSO style, System.Random random, float delay)
    {
        Sprite sprite = style.GroundSprites[random.Next(style.GroundSprites.Count)];
        float scale = style.GroundSize / Mathf.Max(0.01f, sprite.bounds.size.x);
        SpriteRenderer renderer = AddSprite("Ground", sprite, position, GroundOrder, random.Next(2) == 0);
        Rise(renderer.transform, scale, style.RiseDuration, delay, Ease.OutCubic);
    }

    private SpriteRenderer AddSprite(string name, Sprite sprite, Vector2 position, int order, bool flip)
    {
        var item = new GameObject(name);
        item.transform.SetParent(root.transform, false);
        item.transform.position = new Vector3(position.x, position.y, 0f);
        var renderer = item.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        renderer.flipX = flip;
        return renderer;
    }

    // Trồi lên từ scale 0 có trễ; giữ danh sách để dừng tween khi hủy giữa chừng.
    private void Rise(Transform target, float scale, float duration, float delay, Ease ease)
    {
        target.localScale = Vector3.zero;
        animated.Add(target);
        Tween.Scale(target, Vector3.zero, new Vector3(scale, scale, 1f), duration, ease, startDelay: delay);
    }

    // Rào: lõi mảnh + quầng rộng mờ, cùng một material; nhịp sáng/tối chạy bằng một tween lặp.
    private void AddBarrier(Vector2[] corners, BossArenaStyleSO style)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) throw new System.InvalidOperationException("Không tìm thấy shader để vẽ rào đấu trường.");
        barrierMaterial = new Material(shader);
        barrierColor = style.BarrierColor;
        glow = AddLine("Barrier Glow", corners, style.GlowWidth);
        core = AddLine("Barrier Core", corners, style.BarrierWidth);
        SetPulse(1f);
        Tween.Custom(this, 1f, 0.45f, style.PulsePeriod * 0.5f, (visual, value) => visual.SetPulse(value),
            Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);
    }

    private LineRenderer AddLine(string name, Vector2[] corners, float width)
    {
        var item = new GameObject(name);
        item.transform.SetParent(root.transform, false);
        var line = item.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = corners.Length;
        for (int i = 0; i < corners.Length; i++) line.SetPosition(i, corners[i]);
        line.startWidth = line.endWidth = width;
        line.numCornerVertices = 2;
        line.sharedMaterial = barrierMaterial;
        line.sortingOrder = BarrierOrder;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    // Lõi giữ màu gốc nhân độ sáng; quầng cùng màu nhưng mờ hơn nhiều để trông như tỏa sáng.
    private void SetPulse(float intensity)
    {
        if (core == null || glow == null) return;
        Color coreColor = new Color(barrierColor.r, barrierColor.g, barrierColor.b, barrierColor.a * intensity);
        Color glowColor = new Color(barrierColor.r, barrierColor.g, barrierColor.b, barrierColor.a * intensity * 0.25f);
        core.startColor = core.endColor = coreColor;
        glow.startColor = glow.endColor = glowColor;
    }

    #endregion

    #region Cleanup

    /// <summary>Dừng mọi tween rồi hủy toàn bộ tường. Gọi lại nhiều lần không sao.</summary>
    public void Clear()
    {
        Tween.StopAll(onTarget: this);
        foreach (Transform target in animated) if (target != null) Tween.StopAll(onTarget: target);
        animated.Clear();
        if (root != null) Object.Destroy(root);
        if (barrierMaterial != null) Object.Destroy(barrierMaterial);
        root = null;
        barrierMaterial = null;
        core = glow = null;
    }

    #endregion
}
