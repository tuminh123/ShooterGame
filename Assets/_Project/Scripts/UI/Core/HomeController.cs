using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

/// <summary>
/// Home: giữa màn là thẻ chọn màn (icon, mũi tên, phần thưởng) và nút Play; giữ bố cục có sẵn cho các tính năng nối sau.
/// Màn còn khóa vẫn xem được, nhưng Play chỉ hiện thông báo phải vượt màn trước (luật mở khóa thuộc miền Stage).
/// Thanh bar dưới (mở màn Character, về Home) do HomeNavigationBar quản lý, nằm ngoài MainUI để hiện cả ở màn Character.
/// Số tiền do CurrencyBarView trên Topbar dùng chung hiển thị (Topbar nằm ngoài MainUI, HomeNavigationBar bật/tắt).
/// </summary>
public sealed class HomeController : UIPanelController
{
    #region References

    [SerializeField] private Button playButton;
    [Tooltip("Hiệu ứng nhún của nút Play; chạy xong mới bắt đầu trận, dùng unscaled time khi Home đang pause.")]
    [SerializeField] private SinglePanelPopupTween playTween;

    [Header("Chọn màn (giữa Home)")]
    [SerializeField] private HomeStageView stageView;
    [Tooltip("Dòng thông báo dùng chung (Layer_Popups/NoticeToast).")]
    [SerializeField] private NoticeToastView notice;
    [Tooltip("Nguồn icon tiền cho ô thưởng, dùng chung với popup kết quả.")]
    [SerializeField] private EquipmentThemeSO rewardTheme;
    [SerializeField] private string amountFormat = "x{0}";
    [SerializeField] private string levelFormat = "Lv.{0}";
    [SerializeField] private Color rewardFrame = new Color(0.45f, 0.48f, 0.56f, 1f);
    [Tooltip("{0} = số thứ tự màn (1, 2, 3…).")]
    [SerializeField] private string stageNumberFormat = "STAGE {0}";
    [Tooltip("{0} = tên màn phải vượt trước.")]
    [SerializeField] private string lockedNoticeFormat = "Clear {0} first!";
    [SerializeField] private string firstClearHeader = "FIRST CLEAR REWARDS";
    [SerializeField] private string rewardsHeader = "REWARDS";

    [Header("Mission")]
    [Tooltip("Nút Quest mở màn Mission; chấm báo do NotificationBadgeView (khóa Quest) trên nút lo.")]
    [SerializeField] private Button questButton;
    [SerializeField] private MissionScreenController missionScreen;

    [Header("Login Check-in")]
    [Tooltip("Mỗi lịch đăng nhập một nút riêng ở Home (7 ngày, 30 ngày, event…).")]
    [SerializeField] private LoginEntry[] loginEntries = Array.Empty<LoginEntry>();
    [SerializeField] private LoginCheckInPopup loginPopup;
    [Tooltip("{0} = ngày, {1} = giờ.")]
    [SerializeField] private string timerDaysFormat = "{0}d {1}h";
    [Tooltip("{0} = giờ, {1} = phút.")]
    [SerializeField] private string timerHoursFormat = "{0}h {1}m";

    /// <summary>
    /// Nút ở Home của một lịch đăng nhập: bấm mở đúng lịch đó, đồng hồ khi lịch có hạn, ẩn khi lịch đóng.
    /// Chấm than do NotificationBadgeView (khóa Login + ID lịch) trên nút lo.
    /// </summary>
    [Serializable]
    private sealed class LoginEntry
    {
        [Tooltip("ID của LoginCheckInCalendarSO.")]
        public string calendarId;
        public Button button;
        [Tooltip("Thời gian còn lại của kỳ (Month/Period/Event); lịch 7 ngày không có hạn thì ẩn.")]
        public TMP_Text timer;
        [NonSerialized] public UnityEngine.Events.UnityAction listener; // Giữ để gỡ đúng listener đã gắn.
    }

    #endregion

    #region Dependencies And State

    private IGameState game;
    private IScreenTransition transition;
    private IStageSelection stages;
    private IStageProgress stageProgress;
    private ILoginCheckIn checkIn;
    private IGameClock clock;
    private RewardSlotFactory slotFactory;
    private readonly List<IReward> rewardBuffer = new List<IReward>(); // Gộp thưởng lần đầu + thưởng thắng để xem trước.
    private int stageIndex = -1; // Màn đang xem trong Stage Database; -1 = chưa vẽ lần nào.
    private float nextLoginCheck;
    private bool shown; // Home đang là màn hiện (không bị màn Mission/Character… che); khác WantsVisible vẫn true khi Home nằm dưới stack.
    private bool starting;
    private bool subscribed;

    #endregion

    #region Lifecycle

    /// <summary>SceneContext inject các service cần cho màn Home.</summary>
    [Inject]
    public void Construct(IGameState gameState, IScreenTransition screenTransition,
        IStageSelection stageSelection, IStageProgress stageProgressReader, ILoginCheckIn loginCheckIn, IGameClock gameClock)
    {
        Unsubscribe();
        game = gameState;
        transition = screenTransition;
        stages = stageSelection;
        stageProgress = stageProgressReader;
        checkIn = loginCheckIn;
        clock = gameClock;
        if (stageView == null || notice == null || rewardTheme == null)
            throw new InvalidOperationException("Assign Stage View, Notice and Reward Theme on HomeController.");
        slotFactory = new RewardSlotFactory(rewardTheme, amountFormat, levelFormat, rewardFrame);
        if (isActiveAndEnabled) Subscribe();
    }

    private void OnEnable()
    {
        if (playButton != null) playButton.onClick.AddListener(Play);
        stageView.PrevClicked += ShowPreviousStage;
        stageView.NextClicked += ShowNextStage;
        if (questButton != null) questButton.onClick.AddListener(OpenMissions);
        foreach (LoginEntry entry in loginEntries)
        {
            if (entry.button == null) continue;
            string calendarId = entry.calendarId;
            entry.listener ??= () => OpenLogin(calendarId);
            entry.button.onClick.AddListener(entry.listener);
        }
        Subscribe();
    }

    private void OnDisable()
    {
        if (playButton != null) playButton.onClick.RemoveListener(Play);
        stageView.PrevClicked -= ShowPreviousStage;
        stageView.NextClicked -= ShowNextStage;
        if (questButton != null) questButton.onClick.RemoveListener(OpenMissions);
        foreach (LoginEntry entry in loginEntries)
            if (entry.button != null && entry.listener != null) entry.button.onClick.RemoveListener(entry.listener);
        Unsubscribe();
        starting = false;
        if (playTween != null) playTween.StopAndReset();
    }

    // Lịch đăng nhập đổi (nhận quà, sang ngày) thì vẽ lại nút. Thẻ màn không cần nghe event: tiến độ vượt màn chỉ đổi
    // trong trận, và mỗi lần Home hiện lại đều vẽ lại thẻ (SetVisible).
    private void Subscribe()
    {
        if (subscribed || checkIn == null) return;
        subscribed = true;
        checkIn.Changed += DrawLogin;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        subscribed = false;
        checkIn.Changed -= DrawLogin;
    }

    // Home pause (timeScale = 0) nên dùng unscaled time: mỗi giây chạy đồng hồ của các lịch. Việc kiểm tra sang ngày mới
    // (chấm báo, mở/đóng lịch) do NotificationManager làm cho mọi miền; lịch đổi thì Changed → DrawLogin.
    // Popup đăng nhập tự mở ở đây (không phải trong popup) vì object popup có thể đang tắt; chờ hết chuyển cảnh để không bật lúc màn còn tối.
    private void Update()
    {
        if (!shown || checkIn == null || game.State != GameState.Home) return;
        if (loginPopup != null && !starting && !transition.IsTransitioning) loginPopup.TryAutoOpen();
        if (Time.unscaledTime < nextLoginCheck) return;
        nextLoginCheck = Time.unscaledTime + 1f;
        DrawLoginTimer();
    }

    #endregion

    #region Visibility

    // Chỉ trượt khi đổi qua lại với màn menu (UIManager gọi hai bên cùng lúc nên hai màn đẩy nhau): PlayTransition = true.
    // Vào trận / từ trận về Home thì bật/tắt ngay: ScreenTransition đã làm màn tối dần, UIManager truyền PlayTransition = false.
    public override void SetVisible(bool visible)
    {
        shown = visible; // Popup đăng nhập đè lên Home do UIManager tự đóng khi Home không còn là màn hiện.
        bool hasSlide = TryGetComponent(out SlideTransition slide);
        if (!visible)
        {
            if (hasSlide && PlayTransition) slide.PlayOut();
            else if (hasSlide) slide.SetVisibleInstant(false);
            else gameObject.SetActive(false);
            return;
        }
        if (hasSlide && PlayTransition) slide.PlayIn();
        else if (hasSlide) slide.SetVisibleInstant(true);
        else gameObject.SetActive(true);
        // Chỉ các nút đã có chức năng được bấm; phần còn lại của bố cục giữ nguyên nhưng tắt.
        foreach (Selectable control in GetComponentsInChildren<Selectable>(true))
            control.interactable = control == playButton || control == questButton || IsLoginButton(control) ||
                stageView.Owns(control);
        // Vào Home từ loading hoặc từ trận (không trượt): đưa tới màn mở khóa xa nhất (vừa thắng màn 1 thì thấy ngay màn 2).
        // Trượt về từ màn menu (Character, Bag…) thì giữ màn người chơi đang xem.
        if (!PlayTransition || stageIndex < 0) stageIndex = HighestUnlockedIndex();
        DrawStage(0);
        DrawLogin();
    }

    #endregion

    #region Stage Select

    // Scene inject trước ProgressionManager.Initialize; chỉ đọc tiến trình khi đã tới Home.
    private bool CanReadStages => stages != null && game != null && game.State == GameState.Home;

    private IReadOnlyList<StageDataSO> Stages => stages.Database.Stages;

    private int HighestUnlockedIndex()
    {
        if (!CanReadStages) return 0;
        int highest = 0;
        for (int i = 0; i < Stages.Count; i++)
            if (stages.IsUnlocked(Stages[i])) highest = i;
        return highest;
    }

    private void ShowPreviousStage() => StepStage(-1);
    private void ShowNextStage() => StepStage(1);

    private void StepStage(int step)
    {
        if (starting || !CanReadStages) return;
        int next = Mathf.Clamp(stageIndex + step, 0, Stages.Count - 1);
        if (next == stageIndex) return;
        stageIndex = next;
        UIAudio.PlayFrom(this, AudioId.HapticLight); // Lật sang màn khác: một chạm nhẹ như lật trang.
        DrawStage(step);
    }

    // Chưa thắng lần đầu: xem trước cả thưởng lần đầu lẫn thưởng thắng (đúng gói StageRewards sẽ trao); đã thắng: chỉ thưởng thắng.
    private void DrawStage(int direction)
    {
        if (!CanReadStages || stageIndex < 0 || stageIndex >= Stages.Count) return;
        StageDataSO stage = Stages[stageIndex];
        bool cleared = stageProgress.HasFirstCleared(stage.StageId);
        rewardBuffer.Clear();
        if (!cleared) rewardBuffer.AddRange(stage.FirstClearStageRewards);
        rewardBuffer.AddRange(stage.VictoryRewards);

        stageView.Show(new HomeStageModel(
            stage.Icon,
            string.Format(CultureInfo.InvariantCulture, stageNumberFormat, stageIndex + 1),
            stage.DisplayName,
            !stages.IsUnlocked(stage),
            stageIndex > 0,
            stageIndex < Stages.Count - 1,
            cleared ? rewardsHeader : firstClearHeader,
            slotFactory.Preview(rewardBuffer)), direction);
    }

    // Màn khóa: lắc icon và nhắc tên màn phải vượt trước. Màn mở: chọn màn đó cho lượt tới (Stage chỉ cho đổi khi không có trận).
    private bool TrySelectViewedStage()
    {
        StageDataSO stage = Stages[stageIndex];
        if (!stages.IsUnlocked(stage))
        {
            string previous = stageIndex > 0 ? Stages[stageIndex - 1].DisplayName : stage.DisplayName;
            notice.ShowError(string.Format(CultureInfo.InvariantCulture, lockedNoticeFormat, previous));
            stageView.ShakeLocked();
            return false;
        }
        if (stages.CurrentStage != stage) stages.SelectStage(stage.StageId);
        return true;
    }

    #endregion

    #region Home Actions

    private void OpenMissions()
    {
        if (!starting && missionScreen != null) missionScreen.Open();
    }

    private void OpenLogin(string calendarId)
    {
        if (!starting && loginPopup != null) loginPopup.Open(calendarId);
    }

    private bool IsLoginButton(Selectable control)
    {
        foreach (LoginEntry entry in loginEntries)
            if (entry.button == control) return true;
        return false;
    }

    // Chỉ đọc tiến độ khi đã tới Home. Lịch đang đóng (event hết hạn, chưa có giờ server) thì ẩn nút; ẩn nút thì
    // NotificationBadgeView trên nút cũng tắt chấm theo.
    private void DrawLogin()
    {
        if (checkIn == null || game == null || game.State != GameState.Home) return;
        foreach (LoginEntry entry in loginEntries)
        {
            LoginCheckInCalendar calendar = FindCalendar(entry.calendarId);
            bool open = calendar != null && calendar.IsOpen;
            if (entry.button != null && entry.button.gameObject.activeSelf != open) entry.button.gameObject.SetActive(open);
        }
        DrawLoginTimer();
    }

    // Đồng hồ trên từng nút: thời gian còn lại của kỳ; lịch không có hạn (7 ngày) thì ẩn chữ.
    private void DrawLoginTimer()
    {
        foreach (LoginEntry entry in loginEntries)
        {
            if (entry.timer == null) continue;
            string text = null;
            LoginCheckInCalendar calendar = FindCalendar(entry.calendarId);
            if (calendar != null && calendar.IsOpen && calendar.EndsAt != DateTime.MaxValue &&
                clock.TryGetUtcNow(calendar.Data.Clock, out DateTime now))
                text = FormatTimeLeft(calendar.EndsAt - now);
            bool show = text != null;
            if (entry.timer.gameObject.activeSelf != show) entry.timer.gameObject.SetActive(show);
            if (show) entry.timer.text = text;
        }
    }

    private LoginCheckInCalendar FindCalendar(string calendarId)
    {
        foreach (LoginCheckInCalendar calendar in checkIn.Calendars)
            if (string.Equals(calendar.Data.Id, calendarId, StringComparison.Ordinal)) return calendar;
        return null;
    }

    private string FormatTimeLeft(TimeSpan left)
    {
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        return left.Days > 0
            ? string.Format(CultureInfo.InvariantCulture, timerDaysFormat, left.Days, left.Hours)
            : string.Format(CultureInfo.InvariantCulture, timerHoursFormat, left.Hours, left.Minutes);
    }

    private void Play()
    {
        if (starting || game == null || game.State != GameState.Home || transition == null || transition.IsTransitioning) return;
        if (!TrySelectViewedStage()) return;
        starting = true; // Chặn click lặp và đổi màn trong lúc nút đang nhún.
        UIAudio.PlayFrom(this, AudioId.HapticMedium);
        if (playTween != null) playTween.PlayOpen(CompletePlay);
        else CompletePlay();
    }

    // Callback bị hủy khi Home đóng; không để tween cũ tự khởi động một lượt khác.
    // Thanh bar không trượt lúc vào trận: nó tắt ngay cùng Home khi màn đã tối (xem HomeNavigationBar.Refresh).
    private void CompletePlay()
    {
        if (!starting) return;
        starting = false;
        if (isActiveAndEnabled && game != null && game.State == GameState.Home) transition.StartBattle();
    }

    #endregion
}
