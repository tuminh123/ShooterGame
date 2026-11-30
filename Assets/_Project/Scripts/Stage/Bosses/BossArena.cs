using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Đấu trường Boss: dọn quái thường, khóa vùng di chuyển, dựng tường (<see cref="BossArenaVisual"/>), kéo Player và Elite vào trong rồi sinh Boss.
/// Do <see cref="BossSpawnSystem"/> sở hữu (StageManager tạo và truyền vào); không bind vào Zenject.
/// </summary>
internal sealed class BossArena
{

    #region Dependencies And State
    private readonly ICharacterRegistry characters;
    private readonly IPlayerReader players;
    private readonly EnemySpawner spawner; // Tạo/thu hồi quái, vùng sinh; do StageManager tạo và dùng chung cho mọi system.
    private readonly IMovementArena movement;
    private readonly BossArenaVisual visual = new BossArenaVisual(); // Đá, nền, rào: chỉ là hình.

    #endregion

    #region Initialization

    public BossArena(
        ICharacterRegistry characterRegistry,
        IPlayerReader playerReader,
        EnemySpawner spawner,
        IMovementArena movementArena)
    {
        this.spawner = spawner ?? throw new System.ArgumentNullException(nameof(spawner));
        this.characters = characterRegistry;
        this.players = playerReader;
        this.movement = movementArena; // SimulationManager (SimulationContracts.cs).
    }

    #endregion

    #region Runtime Operations

    /// <summary>Dọn enemy thường, giữ Elite, mở ranh giới và tạo Boss trong vùng.</summary>
    public CharacterView Summon(CharacterDataSO data, int level, Vector2 arenaSize, BossArenaStyleSO style)
    {
        CharacterView player = players.CurrentPlayer;
        if (player == null || data == null || style == null || arenaSize.x <= 0f || arenaSize.y <= 0f)
            throw new System.InvalidOperationException("Boss cần player, dữ liệu hợp lệ, Arena Style và đấu trường dương.");

        Vector2 center = player.transform.position;
        Bounds bounds = new Bounds(center, new Vector3(arenaSize.x, arenaSize.y, 100f));
        Clear();
        movement.SetArenaBounds(bounds);
        visual.Build(center, arenaSize, style);
        var currentCharacters = new List<CharacterView>(characters.Characters.Keys);
        foreach (CharacterView enemy in currentCharacters)
        {
            if (enemy == null || enemy.RuntimeData == null || enemy.RuntimeData.Team != CharacterTeam.Enemy || enemy.IsElite)
                continue;
            spawner.Despawn(enemy);
        }
        ClampIntoArena(player.transform, bounds);
        foreach (CharacterView enemy in currentCharacters)
            if (enemy != null && enemy.IsElite && enemy.RuntimeData != null) ClampIntoArena(enemy.transform, bounds);

        Vector2 bossPosition = center + Vector2.up * (arenaSize.y * 0.3f);
        return spawner.Spawn(data, level, bossPosition);
    }

    #endregion

    #region Cleanup

    /// <summary>Gỡ ranh giới giữa lượt chơi.</summary>
    public void Clear()
    {
        movement.SetArenaBounds(null);
        visual.Clear();
    }

    #endregion

    #region Runtime Operations

    /// <summary>Kẹp vị trí nhân vật vào bên trong đấu trường.</summary>
    private static void ClampIntoArena(Transform target, Bounds bounds)
    {
        Vector3 point = target.position;
        point.x = Mathf.Clamp(point.x, bounds.min.x, bounds.max.x);
        point.y = Mathf.Clamp(point.y, bounds.min.y, bounds.max.y);
        target.position = point;
    }

    #endregion

}
