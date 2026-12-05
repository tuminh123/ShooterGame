using System;
using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Dữ liệu một lần vẽ thẻ màn ở Home; HomeController dựng, View chỉ hiển thị.</summary>
public readonly struct HomeStageModel
{
    public readonly Sprite Icon;
    public readonly string Number; // "STAGE 2"
    public readonly string Title;
    public readonly bool Locked;
    public readonly bool CanPrev;
    public readonly bool CanNext;
    public readonly string RewardHeader;
    public readonly IReadOnlyList<RewardSlotModel> Rewards;

    public HomeStageModel(Sprite icon, string number, string title, bool locked, bool canPrev, bool canNext,
        string rewardHeader, IReadOnlyList<RewardSlotModel> rewards)
    {
        Icon = icon;
        Number = number;
        Title = title;
        Locked = locked;
        CanPrev = canPrev;
        CanNext = canNext;
        RewardHeader = rewardHeader;
        Rewards = rewards;
    }
}

/// <summary>
/// Thẻ chọn màn giữa Home: icon màn lơ lửng, tên, hai mũi tên đổi màn, khóa và hàng ô thưởng.
/// Chỉ hiển thị và báo click; luật mở khóa và việc vào trận do HomeController hỏi miền Stage.
/// </summary>
/// <remarks>
/// Icon nằm trong một node cha riêng (<see cref="iconFloat"/>): node cha lơ lửng mãi, còn icon con chạy hiệu ứng đổi màn,
/// nên hai tween không giành nhau cùng một thuộc tính. Mọi tween dùng unscaled time vì Home đang pause (timeScale = 0).
/// </remarks>
public sealed class HomeStageView : MonoBehaviour
{
    #region References

    [Tooltip("Node cha của icon: lơ lửng lên xuống liên tục.")]
    [SerializeField] private RectTransform iconFloat;
    [Tooltip("Hình màn (StageDataSO.Icon); chạy hiệu ứng trượt vào khi đổi màn.")]
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text numberText;
    [SerializeField] private TMP_Text titleText;
    [Tooltip("Ổ khóa đè lên icon khi màn chưa mở.")]
    [SerializeField] private GameObject lockBadge;
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text rewardHeader;
    [SerializeField] private Transform rewardRoot;
    [SerializeField] private RewardSlotView slotPrefab;

    #endregion

    #region Animation Settings

    [Header("Hiệu ứng")]
    [Tooltip("Màu phủ icon khi màn còn khóa.")]
    [SerializeField] private Color lockedTint = new Color(0.32f, 0.34f, 0.42f, 1f);
    [Tooltip("Biên độ lơ lửng (px) của icon.")]
    [SerializeField] private float floatDistance = 14f;
    [Tooltip("Giây thực cho một lượt bay lên (lượt hạ xuống bằng thời gian này).")]
    [SerializeField, Min(0.1f)] private float floatHalfCycle = 1.4f;
    [Tooltip("Khoảng trượt ngang (px) của icon khi đổi màn.")]
    [SerializeField] private float swapOffset = 160f;
    [SerializeField, Min(0.05f)] private float swapDuration = 0.32f;
    [Tooltip("Độ trễ giữa hai ô thưởng khi chúng nảy lên.")]
    [SerializeField, Min(0f)] private float slotStagger = 0.05f;

    #endregion

    #region State

    private readonly List<RewardSlotView> slots = new List<RewardSlotView>();
    private Tween floatTween;
    private Sequence swapSequence;
    private Tween shakeTween;
    private Vector2 floatRest; // Vị trí gốc của node lơ lửng, chụp lần đầu để Stop trả đúng chỗ đã chỉnh trong scene.
    private Vector2 iconRest;
    private bool hasRest;

    /// <summary>Bấm mũi tên trái.</summary>
    public event Action PrevClicked;
    /// <summary>Bấm mũi tên phải.</summary>
    public event Action NextClicked;

    #endregion

    #region Lifecycle

    private void OnEnable()
    {
        CaptureRest();
        prevButton.onClick.AddListener(OnPrev);
        nextButton.onClick.AddListener(OnNext);
        floatTween = Tween.UIAnchoredPositionY(iconFloat, floatRest.y, floatRest.y + floatDistance, floatHalfCycle,
            Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo, useUnscaledTime: true);
    }

    private void OnDisable()
    {
        prevButton.onClick.RemoveListener(OnPrev);
        nextButton.onClick.RemoveListener(OnNext);
        floatTween.Stop();
        swapSequence.Stop();
        shakeTween.Stop();
        iconFloat.anchoredPosition = floatRest;
        ResetIcon();
        ResetSlots();
    }

    private void CaptureRest()
    {
        if (hasRest) return;
        hasRest = true;
        floatRest = iconFloat.anchoredPosition;
        iconRest = icon.rectTransform.anchoredPosition;
    }

    private void OnPrev() => PrevClicked?.Invoke();
    private void OnNext() => NextClicked?.Invoke();

    #endregion

    #region Display

    /// <summary>Có phải nút của thẻ màn không (Home chỉ bật các nút đã có chức năng).</summary>
    public bool Owns(Selectable control) => control == prevButton || control == nextButton;

    /// <summary>
    /// Vẽ một màn. <paramref name="direction"/>: -1 vừa bấm trái, +1 vừa bấm phải (icon trượt vào từ phía đó), 0 vẽ ngay.
    /// </summary>
    public void Show(HomeStageModel model, int direction)
    {
        CaptureRest();
        icon.sprite = model.Icon;
        icon.enabled = model.Icon != null;
        icon.preserveAspect = true;
        numberText.text = model.Number;
        titleText.text = model.Title;
        lockBadge.SetActive(model.Locked);
        prevButton.gameObject.SetActive(model.CanPrev);
        nextButton.gameObject.SetActive(model.CanNext);
        rewardHeader.text = model.RewardHeader;
        RewardSlotView.BindAll(slots, slotPrefab, rewardRoot, model.Rewards);

        Color tint = model.Locked ? lockedTint : Color.white;
        if (direction == 0 || !isActiveAndEnabled)
        {
            swapSequence.Stop();
            ResetIcon();
            ResetSlots();
            icon.color = tint;
            return;
        }
        PlaySwap(direction, tint);
        PopSlots(model.Rewards.Count);
    }

    /// <summary>Lắc icon khi bấm Play ở màn còn khóa, kèm thông báo do Controller hiện.</summary>
    public void ShakeLocked()
    {
        if (!isActiveAndEnabled) return;
        shakeTween.Stop();
        icon.rectTransform.anchoredPosition = iconRest;
        shakeTween = Tween.ShakeLocalPosition(icon.rectTransform, new Vector3(18f, 0f, 0f), 0.35f, frequency: 14,
            useUnscaledTime: true);
    }

    // Icon mới trượt vào từ phía mũi tên vừa bấm, phóng từ nhỏ lên kèm nảy nhẹ, hiện dần.
    private void PlaySwap(int direction, Color tint)
    {
        swapSequence.Stop();
        shakeTween.Stop();
        RectTransform rect = icon.rectTransform;
        Vector2 from = iconRest + new Vector2(direction * swapOffset, 0f);
        Color hidden = tint;
        hidden.a = 0f;
        swapSequence = Sequence.Create(useUnscaledTime: true)
            .Group(Tween.UIAnchoredPosition(rect, from, iconRest, swapDuration, Ease.OutCubic))
            .Group(Tween.Scale(rect, Vector3.one * 0.82f, Vector3.one, swapDuration, Ease.OutBack))
            .Group(Tween.Color(icon, hidden, tint, swapDuration * 0.6f, Ease.OutQuad));
    }

    // Các ô thưởng nảy lên lần lượt, để mắt người chơi thấy phần thưởng đã đổi theo màn.
    private void PopSlots(int count)
    {
        for (int i = 0; i < count && i < slots.Count; i++)
        {
            Transform slot = slots[i].transform;
            Tween.StopAll(slot);
            Tween.Scale(slot, Vector3.one * 0.6f, Vector3.one, 0.28f, Ease.OutBack, startDelay: i * slotStagger,
                useUnscaledTime: true);
        }
    }

    private void ResetIcon()
    {
        shakeTween.Stop();
        RectTransform rect = icon.rectTransform;
        rect.anchoredPosition = iconRest;
        rect.localScale = Vector3.one;
    }

    // Tween nảy bị cắt giữa chừng (đổi màn liên tục, Home tắt) không được để ô thưởng kẹt ở kích thước nhỏ.
    private void ResetSlots()
    {
        foreach (RewardSlotView slot in slots)
        {
            Tween.StopAll(slot.transform);
            slot.transform.localScale = Vector3.one;
        }
    }

    #endregion
}
