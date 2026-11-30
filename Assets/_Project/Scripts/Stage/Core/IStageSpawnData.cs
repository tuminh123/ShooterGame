using System.Collections.Generic;

/// <summary>
/// Đánh dấu một DataSO spawn được phép nằm trong danh sách Spawn Data của <see cref="StageDataSO"/>
/// (WaveConfigSO, EnemyPatternSO, BossSpawnDataSO). Inspector và StageDataSO dùng nó để chặn gán nhầm asset.
/// </summary>
/// <remarks>
/// Data không tự tạo system: StageManager chọn system theo loại data bằng một switch duy nhất (xem StageManager.Execute).
/// Thêm loại spawn mới = thêm DataSO + system + một nhánh trong switch đó.
/// </remarks>
public interface IStageSpawnData
{
    /// <summary>Kiểm tra cấu hình asset trước khi khởi chạy.</summary>
    void Validate();

    /// <summary>Thêm mọi nhân vật asset này có thể spawn vào <paramref name="result"/>.</summary>
    /// <remarks>
    /// GamePrewarm chỉ tạo sẵn visual cho nhân vật thật sự xuất hiện trong Stage. Mỗi loại data tự liệt kê nhân vật
    /// của mình, nên GamePrewarm không cần biết cấu trúc wave/pattern/boss, và loại spawn mới chỉ cần implement hàm này.
    /// </remarks>
    void CollectCharacters(HashSet<CharacterDataSO> result);
}
