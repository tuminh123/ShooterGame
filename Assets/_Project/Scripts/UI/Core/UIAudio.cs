using UnityEngine;
using Zenject;

/// <summary>
/// Điểm phát âm cho UI, gắn một lần trên Canvas gốc. View con (kể cả clone tạo từ prefab bằng <c>Instantiate</c>)
/// tìm nó bằng <c>GetComponentInParent</c> thay vì tự inject <see cref="IAudio"/>.
/// </summary>
/// <remarks>
/// Lý do: thẻ nhân vật, thẻ đồ, thẻ mission... được <c>Instantiate</c> thường, Zenject không inject chúng,
/// nên <see cref="ButtonSound"/> trên prefab sẽ không có IAudio. Component trong scene thì được SceneContext inject sẵn.
/// </remarks>
public sealed class UIAudio : MonoBehaviour
{
    private IAudio audioPlayer;

    [Inject]
    private void Construct(IAudio audio) => audioPlayer = audio;

    /// <summary>Phát một âm UI; trước khi inject xong thì bỏ qua.</summary>
    public void Play(AudioId id) => audioPlayer?.Play(id);

    /// <summary>
    /// Phát qua UIAudio trên Canvas cha của <paramref name="from"/> (rung/âm khi bấm nút, nhận thưởng…).
    /// Mỗi lần gọi tìm lại bằng GetComponentInParent: chỉ dùng cho hành động của người chơi, không dùng mỗi frame.
    /// </summary>
    public static void PlayFrom(Component from, AudioId id)
    {
        UIAudio audio = from != null ? from.GetComponentInParent<UIAudio>(true) : null;
        if (audio != null) audio.Play(id);
    }
}
