using UnityEngine;

/// <summary>
/// Cú lùi của MỘT nhân vật: dịch một quãng cố định trong một khoảng thời gian, theo hướng chốt lúc bắt đầu.
/// Quái dùng khi bị đẩy/kéo hoặc phản lực sau khi cắn Player; Player dùng khi bị skill đẩy/kéo.
/// </summary>
/// <remarks>
/// Dịch chuyển bằng lệnh Move của <see cref="CharacterView"/> (MovementSystem), không dùng lực Rigidbody.
/// Không gây choáng hay khóa skill; cooldown vẫn do skill quản lý. Trước đây tên là EnemyKnockback (chỉ quái dùng);
/// gom về đây để Player và quái dùng chung một cách lùi.
/// </remarks>
internal sealed class CharacterKnockback
{
    #region State

    private float remaining; // Giây còn lại của lần lùi hiện tại.
    private float distance;
    private float duration;
    private Vector2 direction; // Hướng lùi chốt lúc bắt đầu, không đổi trong lúc lùi.

    /// <summary>Đang lùi: controller bỏ qua input/AI di chuyển cho tới khi xong.</summary>
    internal bool IsActive => remaining > 0f;

    #endregion

    #region Knockback

    /// <summary>
    /// Bắt đầu lùi theo <paramref name="away"/>. Trả false (không làm gì) nếu quãng lùi bằng 0
    /// hoặc vỏ đang tắt.
    /// </summary>
    internal bool Start(CharacterView view, Vector2 away, float knockbackDistance, float knockbackDuration)
    {
        if (knockbackDistance <= 0f || !view.isActiveAndEnabled) return false;

        distance = knockbackDistance;
        duration = Mathf.Max(0.01f, knockbackDuration);
        if (away.sqrMagnitude < 0.000001f) away = Vector2.right;
        direction = away.normalized;
        remaining = duration;
        return true;
    }

    /// <summary>
    /// Gửi một bước lùi của frame. Trả false khi không còn đang lùi.
    /// </summary>
    /// <param name="faceTarget">Nhân vật để quay mặt về trong lúc lùi (quái nhìn Player); null = quay ngược hướng lùi.</param>
    internal bool Apply(CharacterView view, CharacterView faceTarget)
    {
        if (remaining <= 0f) return false;
        // Frame không trôi (timeScale 0): giữ cú lùi, không gửi lệnh (tránh chia cho 0).
        if (Time.deltaTime <= 0f) return true;

        float stepTime = Mathf.Min(Time.deltaTime, remaining);
        remaining = Mathf.Max(0f, remaining - stepTime);
        // Bước cuối chỉ dùng phần duration còn lại, tránh lùi quá quãng đường cấu hình.
        float speed = (distance / duration) * (stepTime / Time.deltaTime);
        float facing = faceTarget != null ? faceTarget.transform.position.x - view.transform.position.x : -direction.x;
        view.Move(direction, speed, facingDirection: facing);
        return true;
    }

    /// <summary>Hủy lần lùi đang chạy (controller dispose).</summary>
    internal void Clear() => remaining = 0f;

    #endregion
}
