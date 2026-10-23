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
            "البحث العام معطل في PureGram — يقتصر البحث على محادثاتك وجهات اتصالك ورسائلك المحلية فقط لحفظ البصر والخصوصية.";

        /// <summary>
        /// Short concise banner text for search tabs and headers.
        /// </summary>
        public static string GlobalSearchDisabledShort =>
            "البحث العام معطل في PureGram";

        /// <summary>
        /// Notice for channels tab indicating that only user-subscribed channels are shown.
        /// </summary>
        public static string ChannelsLocalOnly =>
            "يتم عرض القنوات المشترك بها محلياً فقط. البحث عن قنوات عامة جديدة معطل.";
    }
}
