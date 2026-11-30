using System;

/// <summary>
/// Cổng cast của boss: chờ <see cref="BossSkillPlan.OpeningDelay"/> sau khi xuất hiện, mỗi lượt chỉ một skill được cast,
/// nghỉ <see cref="BossSkillPlan.CastGap"/> giữa hai lượt, và skill pha sau chỉ mở khi HP đủ thấp.
/// </summary>
/// <remarks>
/// Lý do: cooldown của mỗi hành vi bắt đầu từ 0 và chạy độc lập, nên không có cổng thì boss xả mọi skill ngay khi
/// xuất hiện và các skill chồng lên nhau. Cổng chỉ chặn lần CAST; phần tick liên tục (aura, đạn nối đuôi, nhát chém đang chạy)
/// vẫn chạy. Skill nào hết cooldown trước và qua cổng thì cast trước (không xoay vòng cố định).
/// Do <see cref="CharacterSkills"/> sở hữu và dùng lại giữa các lượt spawn; class concrete vì chỉ có một cách chặn.
/// </remarks>
internal sealed class BossCastGate
{
    #region State

    private BossSkillPlan plan; // null = cổng tắt (nhân vật không phải boss).
    private float lockTimer; // > 0: đang chờ mở màn hoặc nghỉ giữa hai lượt.

    /// <summary>Cổng đang áp cho lượt spawn hiện tại.</summary>
    internal bool IsActive => plan != null;

    #endregion

    #region Lifecycle

    /// <summary>Bật cổng cho một lượt spawn boss; boss chưa được cast cho tới hết Opening Delay.</summary>
    internal void Begin(BossSkillPlan plan)
    {
        this.plan = plan ?? throw new ArgumentNullException(nameof(plan));
        lockTimer = plan.OpeningDelay;
    }

    /// <summary>Tắt cổng (kết thúc lượt spawn hoặc nhân vật không phải boss).</summary>
    internal void Clear()
    {
        plan = null;
        lockTimer = 0f;
    }

    /// <summary>Trừ thời gian chờ; gọi mỗi frame trước khi tick skill.</summary>
    internal void Tick(float deltaTime)
    {
        if (plan != null && lockTimer > 0f) lockTimer -= deltaTime;
    }

    #endregion

    #region Cast

    /// <summary>Cổng tắt, hoặc đã hết chờ và HP của boss đã xuống tới ngưỡng mở của <paramref name="skill"/>.</summary>
    internal bool CanCast(SkillDataSO skill, CharacterRuntimeData owner)
    {
        if (plan == null) return true;
        if (lockTimer > 0f || owner == null || owner.MaxHealth <= 0f) return false;
        return owner.CurrentHealth / owner.MaxHealth * 100f <= plan.UnlockHealthPercent(skill);
    }

    /// <summary>Một skill vừa cast thành công: khóa cổng trong Cast Gap.</summary>
    internal void OnCast()
    {
        if (plan != null) lockTimer = plan.CastGap;
    }

    #endregion
}
