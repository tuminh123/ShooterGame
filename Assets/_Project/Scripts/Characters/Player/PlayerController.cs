using Terresquall;
using UnityEngine;

/// <summary>Hành vi của người chơi: hướng di chuyển do joystick (và bàn phím trong Editor/PC) quyết định, trừ lúc bị skill đẩy/kéo.</summary>
/// <remarks>Không giữ HP, không tạo visual, không có AI. Mọi khả năng khác dùng mặc định của <see cref="CharacterControllerBase"/>.</remarks>
public sealed class PlayerController : CharacterControllerBase
{
    #region State

    private readonly VirtualJoystick joystick; // Input của scene; không lưu tham chiếu scene trên prefab hoặc SO.
    private readonly CharacterKnockback knockback = new CharacterKnockback(); // Cú đẩy/kéo từ skill của đối thủ (boss…).

    #endregion

    #region Construction

    public PlayerController(VirtualJoystick joystick)
    {
        this.joystick = joystick;
    }

    #endregion

    #region Movement

    protected override void TickMovement(CharacterView view, CharacterRuntimeData runtime)
    {
        // Player hết HP thì ngừng di chuyển; luật game over sẽ được bổ sung trong hành vi Player.
        if (!runtime.IsAlive)
        {
            view.Move(Vector2.zero, 0f);
            return;
        }
        // Đang bị đẩy/kéo (rất ngắn, ~0.15s): cú lùi thay cho input của frame này.
        if (knockback.Apply(view, null)) return;
        Vector2 input = StickInput(joystick);
#if UNITY_EDITOR || UNITY_STANDALONE
        // Hỗ trợ kiểm tra bằng bàn phím; giới hạn độ dài sau khi cộng để đi chéo không nhanh hơn.
        input += new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        input = Vector2.ClampMagnitude(input, 1f);
        // MovementSystem chuẩn hóa hướng nên nhân tốc độ với độ nghiêng để giữ điều khiển analog.
        view.Move(input, runtime.FinalStats.moveSpeed * input.magnitude);
    }

    // Joystick trả 0 khi độ nghiêng dưới deadzone rồi nhảy thẳng lên đúng bằng deadzone, nên nhân vật giật từ đứng yên lên
    // 15% tốc độ. Kéo thang deadzone..1 về 0..1 để tốc độ tăng mượt từ 0 mà vẫn giữ vùng chết chống trôi.
    private static Vector2 StickInput(VirtualJoystick stick)
    {
        if (stick == null) return Vector2.zero;
        Vector2 axis = Vector2.ClampMagnitude(stick.GetAxis(), 1f);
        float magnitude = axis.magnitude;
        float deadzone = Mathf.Clamp(stick.deadzone, 0f, 0.95f);
        if (magnitude <= deadzone) return Vector2.zero;
        return axis * ((magnitude - deadzone) / ((1f - deadzone) * magnitude));
    }

    /// <inheritdoc/>
    /// <remarks>Bị skill của đối thủ đẩy (Cleave) hoặc kéo (Death Grasp); hướng/quãng do CombatHits tính.</remarks>
    public override void Push(CharacterView view, Vector2 direction, float distance, float duration)
        => knockback.Start(view, direction, distance, duration);

    #endregion

    #region Death And Cleanup

    protected override void OnDeath(CharacterView view, CharacterRuntimeData runtime)
    {
        // Giữ vỏ cho Lose; GameManager chuyển Lost sau khi visual phát xong.
        knockback.Clear();
        view.Move(Vector2.zero, 0f);
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        knockback.Clear();
        base.Dispose();
    }

    #endregion
}
