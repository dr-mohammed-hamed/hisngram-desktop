//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

namespace Telegram.PureGram.Resources
{
    /// <summary>
    /// User-facing notice strings for PureGram Desktop features.
    /// Supports English and Arabic naturally.
    /// </summary>
    public static class PureStrings
    {
        /// <summary>
        /// Detailed notice explaining that global server search is disabled to protect user gaze and privacy.
        /// </summary>
        public static string GlobalSearchDisabledDetailed =>
            "البحث العام معطل في حصن جرام — يقتصر البحث على محادثاتك وجهات اتصالك ورسائلك المحلية فقط لحفظ البصر والخصوصية.";

        /// <summary>
        /// Short concise banner text for search tabs and headers.
        /// </summary>
        public static string GlobalSearchDisabledShort =>
            "البحث العام معطل في حصن جرام";

        /// <summary>
        /// Notice for channels tab indicating that only user-subscribed channels are shown.
        /// </summary>
        public static string ChannelsLocalOnly =>
            "يتم عرض القنوات المشترك بها محلياً فقط. البحث عن قنوات عامة جديدة معطل.";

        /// <summary>
        /// Masked preview text for blocked channels in the chat list.
        /// </summary>
        public static string ChatCellBlockedPreview => "⛔ محتوى محظور";

        /// <summary>
        /// Masked preview text for locked/unscanned channels in the chat list.
        /// </summary>
        public static string ChatCellLockedPreview => "🔒 مقفلة احترازياً — بانتظار الفحص";

        /// <summary>
        /// Sanitizer notice for forwarded messages originating from explicitly blocked channels.
        /// </summary>
        public static string ForwardedFromBlockedChannelNotice => "هذه الرسالة محولة من قناة محظورة، اتق الله";

        /// <summary>
        /// Advisory dialog title when attempting to navigate to an explicitly blocked channel.
        /// </summary>
        public static string GateDialogBlockedTitle => "🚫 قناة محظورة";

        /// <summary>
        /// Advisory dialog body when attempting to navigate to an explicitly blocked channel.
        /// </summary>
        public static string GateDialogBlockedBody => "هذه القناة تخالف سياسات التطبيق ولا يمكن فتحها.";

        /// <summary>
        /// Advisory dialog title when attempting to navigate to an unscanned/quarantined channel.
        /// </summary>
        public static string GateDialogLockedTitle => "🔒 غير مفحوصة — مقفلة احترازياً";

        /// <summary>
        /// Advisory dialog body when attempting to navigate to an unscanned/quarantined channel.
        /// </summary>
        public static string GateDialogLockedBody => "لم يتم التحقق من أمان هذه القناة بعد، وهي مقفلة احترازياً حتى فحصها والتأكد من سلامتها.";

        /// <summary>
        /// Advisory dialog title when offline and channel security rules cannot be verified.
        /// </summary>
        public static string GateDialogOfflineTitle => "📡 لا يوجد اتصال";

        /// <summary>
        /// Advisory dialog body when offline and channel security rules cannot be verified.
        /// </summary>
        public static string GateDialogOfflineBody => "تعذر التحقق من أمان القناة لعدم الاتصال بالسحابة — يظل القفل الاحترازي مفعلاً.";

        /// <summary>
        /// Prefix for displaying the ban reason in gate advisory dialogs.
        /// </summary>
        public static string GateDialogBanReasonPrefix => "\n\nسبب الحظر: ";

        /// <summary>
        /// Close button label for advisory dialogs.
        /// </summary>
        public static string Close => "إغلاق";
    }
}
