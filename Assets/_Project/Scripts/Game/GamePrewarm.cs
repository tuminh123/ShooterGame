using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Bước Loading: lập kế hoạch số lượng cho mọi miền rồi tạo sẵn pool GameObject và buffer theo batch;
/// chỉ mở Home khi mọi thứ đã sẵn sàng.
/// </summary>
/// <remarks>
/// Do <see cref="GameManager"/> tạo; thay cho PoolPrewarmService cũ. Thuộc miền Game vì kế hoạch cần dung lượng của
/// Character, Combat và Simulation — đặt trong Pool (nằm dưới các miền đó) sẽ tạo vòng phụ thuộc.
/// </remarks>
public sealed class GamePrewarm
{
    #region Dependencies And Progress

    private readonly PoolPrewarmSettingsSO settings;
    private readonly CharacterView characterPrefab;
    private readonly CharacterDatabaseSO characters;
    private readonly StageDatabaseSO stages; // Nguồn danh sách quái/boss thật sự xuất hiện trong trận.
    private readonly CombatAssetsSO combat;
    private readonly LootDatabaseSO loot;
    private readonly IPoolPreparation objects;
    private readonly ICharacterCapacity characterRuntimes; // Runtime nhân vật của miền Character.
    private readonly ICombatCapacity combatCapacity; // Runtime effect và buffer đạn của miền Combat.
    private readonly ISimulationCapacity simulationCapacity; // Buffer job di chuyển và lưới hitbox.

    public bool IsReady { get; private set; }
    public int PreparedObjectCount { get; private set; }
    public float Progress { get; private set; }
    public event Action<float> ProgressChanged;

    #endregion

    #region Injection

    public GamePrewarm(
        PoolPrewarmSettingsSO settings,
        CharacterView characterPrefab,
        CharacterDatabaseSO characters,
        StageDatabaseSO stages,
        CombatAssetsSO combat,
        LootDatabaseSO loot,
        IPoolPreparation poolPreparation,
        ICharacterCapacity characterCapacity,
        ICombatCapacity combatCapacity,
        ISimulationCapacity simulationCapacity)
    {
        this.settings = settings;
        this.characterPrefab = characterPrefab;
        this.characters = characters;
        this.stages = stages;
        this.combat = combat;
        this.loot = loot;
        this.objects = poolPreparation;
        this.characterRuntimes = characterCapacity;
        this.combatCapacity = combatCapacity;
        this.simulationCapacity = simulationCapacity;
    }

    #endregion

    #region Loading Preparation

    // GameManager gọi ở bước khởi tạo; không tự prewarm/spawn ngoài luồng game.
    public async UniTask PrewarmAsync(CancellationToken cancellationToken)
    {
        if (IsReady) return;
        settings.Validate();

        Dictionary<GameObject, int> plan = BuildObjectPlan(out int totalObjects);
        objects.ReserveActiveCapacity(totalObjects);
        PrewarmRuntimeCapacity();
        // Biên dịch sẵn shader hiệu ứng: lần đầu boss đánh / có sét không bị khựng vì GPU biên dịch shader giữa trận.
        if (combat.ShaderWarmup != null && !combat.ShaderWarmup.isWarmedUp) combat.ShaderWarmup.WarmUp();
        await PrewarmObjectsAsync(plan, totalObjects, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        IsReady = true; // Chỉ mở trạng thái sẵn sàng sau khi toàn bộ kế hoạch thành công.
        Progress = 1f;
        ProgressChanged?.Invoke(Progress);
        GameLog.Info($"[PoolPrewarm] Ready: {PreparedObjectCount} objects, " +
            $"{characterRuntimes.AvailableRuntimes} character runtimes; player can spawn.");
    }

    // Kế hoạch prefab → số bản sao cần tạo sẵn, gom từ settings và các database. Trả kèm tổng số object.
    private Dictionary<GameObject, int> BuildObjectPlan(out int totalObjects)
    {
        var plan = new Dictionary<GameObject, int>();
        Add(plan, characterPrefab.gameObject, settings.CharacterShells);
        Add(plan, combat.BulletPrefab.gameObject, settings.Bullets);
        Add(plan, loot.PickupPrefab != null ? loot.PickupPrefab.gameObject : null, settings.Pickups);

        // Player: tướng nào trong database cũng có thể được chọn ở Home, nên mỗi tướng có bản riêng.
        foreach (CharacterDataSO definition in characters.CreateLookup().Values)
            if (definition.Team == CharacterTeam.Player)
                Add(plan, definition.VisualPrefab, settings.PlayerVisuals);

        // Enemy/Boss: chỉ nhân vật có trong Stage data. Database còn nhiều quái chưa dùng ở Stage nào; tạo sẵn
        // cho chúng làm phình hàng nghìn GameObject/Animator mà trận không bao giờ cần.
        var stageCharacters = new HashSet<CharacterDataSO>();
        stages.CollectCharacters(stageCharacters);
        foreach (CharacterDataSO definition in stageCharacters)
            Add(plan, definition.VisualPrefab, definition.IsBoss ? settings.BossVisuals : settings.EnemyVisuals);

        // Mỗi loại VFX cộng thêm EffectShells vỏ dùng chung, để nhiều loại có thể phát cùng lúc.
        // Visual theo loại có số riêng: impact particle nặng hơn vỏ nhiều, số cần khác số vỏ.
        foreach (CombatAssetsSO.EffectEntry effect in combat.EffectEntries)
        {
            Add(plan, combat.EffectPrefab.gameObject, settings.EffectShells);
            Add(plan, effect.VisualPrefab, settings.ImpactVisualsPerType);
        }

        // Đạn không có visual riêng theo loại: vỏ ProjectileView (đã tính ở Bullets) mang sẵn Sprite + Trail và đổi data.
        foreach (PoolPrewarmSettingsSO.PrefabEntry entry in settings.AdditionalPrefabs)
            Add(plan, entry.Prefab, entry.Count);

        totalObjects = 0;
        foreach (int count in plan.Values) totalObjects = checked(totalObjects + count);
        return plan;
    }

    // Tạo sẵn object C# thuần và vùng nhớ job (không phải GameObject): runtime nhân vật, effect, buffer di chuyển.
    private void PrewarmRuntimeCapacity()
    {
        characterRuntimes.PrewarmRuntimes(settings.CharacterRuntimes);
        combatCapacity.PrewarmCapacity(settings.SlowRuntimes, settings.DamageOverTimeRuntimes, settings.Bullets);
        // Tạo sẵn cả vùng nhớ job: chỉ prewarm GameObject sẽ vẫn bị resize buffer trong trận đầu.
        simulationCapacity.PrewarmCapacity(
            movers: checked(settings.CharacterShells + settings.Bullets + settings.Pickups),
            hitboxes: settings.CharacterShells);
    }

    // Tạo bản sao theo kế hoạch, chia nhiều frame để màn Loading vẫn vẽ được thanh tiến độ.
    private async UniTask PrewarmObjectsAsync(Dictionary<GameObject, int> plan, int totalObjects,
        CancellationToken cancellationToken)
    {
        PreparedObjectCount = 0;
        foreach (KeyValuePair<GameObject, int> entry in plan)
        {
            await objects.PrewarmAsync(entry.Key, entry.Value, settings.ObjectsPerFrame, count =>
            {
                PreparedObjectCount += count;
                Progress = totalObjects == 0 ? 1f : (float)PreparedObjectCount / totalObjects;
                ProgressChanged?.Invoke(Progress);
            }, cancellationToken);
            await UniTask.NextFrame(cancellationToken: cancellationToken);
        }
    }

    private static void Add(Dictionary<GameObject, int> plan, GameObject prefab, int count)
    {
        if (count == 0) return;
        if (prefab == null) throw new InvalidOperationException("Missing prefab in prewarm plan.");
        // Hai loại dùng chung prefab visual phải có đủ tổng số clone có thể cùng hoạt động.
        plan.TryGetValue(prefab, out int previous);
        plan[prefab] = checked(previous + count);
    }

    #endregion
}
