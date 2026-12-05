using System.Diagnostics;
using Object = UnityEngine.Object;

/// <summary>
/// Cửa log duy nhất của code game: thay mọi <c>UnityEngine.Debug.Log*</c>. Chỉ chạy trong Unity Editor.
/// </summary>
/// <remarks>
/// <c>[Conditional("UNITY_EDITOR")]</c> làm trình biên dịch <b>xóa cả lời gọi lẫn tham số</b> khi build ra máy, tương đương
/// bọc từng dòng trong <c>#if UNITY_EDITOR</c> nhưng gọn hơn: chuỗi <c>$"..."</c> không được tạo, không tốn CPU, không sinh rác GC.
/// <para>
/// Hệ quả cần nhớ: tham số của lời gọi không được có tác dụng phụ (gọi hàm đổi state, <c>i++</c>…) vì bản build sẽ bỏ qua nó.
/// Bản build cũng không còn log lỗi; muốn giữ log khi test trên điện thoại thì thêm <c>[Conditional("DEVELOPMENT_BUILD")]</c>
/// cạnh từng attribute (nhiều Conditional = chỉ cần một symbol có mặt).
/// </para>
/// </remarks>
public static class GameLog
{
    /// <summary>Thông tin thường (luồng chạy, kết quả test).</summary>
    [Conditional("UNITY_EDITOR")]
    public static void Info(object message, Object context = null) => UnityEngine.Debug.Log(message, context);

    /// <summary>Tình huống lạ nhưng game tự xử lý được (save chưa ghi, data thiếu, sẽ thử lại).</summary>
    [Conditional("UNITY_EDITOR")]
    public static void Warning(object message, Object context = null) => UnityEngine.Debug.LogWarning(message, context);

    /// <summary>Lỗi cấu hình hoặc thao tác thất bại cần sửa.</summary>
    [Conditional("UNITY_EDITOR")]
    public static void Error(object message, Object context = null) => UnityEngine.Debug.LogError(message, context);

    /// <summary>Exception đã bắt để một phần hỏng không kéo sập cả frame; giữ nguyên stack trace.</summary>
    [Conditional("UNITY_EDITOR")]
    public static void Exception(System.Exception exception, Object context = null) => UnityEngine.Debug.LogException(exception, context);
}
