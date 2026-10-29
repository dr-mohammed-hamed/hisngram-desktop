//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

namespace Telegram.PureGram.Config
{
    /// <summary>
    /// Core architectural constants for PureGram Content Guard & AI Choke-Point System.
    /// Strictly aligned with Puregram Android Blueprint.
    /// </summary>
    public static class PuregramConstants
    {
        /// <summary>
        /// Default Cloudflare Worker gateway endpoint for PureGram Guard.
        /// </summary>
        public const string DEFAULT_CLOUDFLARE_URL = "https://puregram-guard-api.mh22887565.workers.dev";

        /// <summary>
        /// Default Supabase fallback endpoint.
        /// </summary>
        public const string DEFAULT_SUPABASE_URL = "https://puregram-guard-api.mh22887565.workers.dev/supabase";

        /// <summary>
        /// Cache file name in ApplicationData.Current.LocalFolder.
        /// Protected with DPAPI encryption for secure zero-tampering offline persistence.
        /// </summary>
        public const string CACHE_FILE_NAME = "puregram_guard_cache.bin";

        /// <summary>
        /// Human-readable admonition text inserted into messages forwarded from blocked or quarantined sources.
        /// </summary>
        public const string BLOCKED_FORWARD_NOTICE = "هذه الرسالة محولة من قناة محظورة, اتق الله";

        /// <summary>
        /// Temporary bypass duration granted to a single channel being actively inspected by AI (60 seconds).
        /// Scoped strictly to the specific canonical channel ID.
        /// </summary>
        public const int BYPASS_DURATION_MS = 60_000;

        /// <summary>
        /// Minimum confidence score required to accept a clean (allow) verdict from AI.
        /// Any result with confidence below 50% is treated as fail-closed REVIEW (Anti-Poisoning rule).
        /// </summary>
        public const int MIN_CLEAN_CONFIDENCE = 50;

        /// <summary>
        /// Minimum confidence score required for an immediate automated ban verdict (80%).
        /// </summary>
        public const int BAN_CONFIDENCE_THRESHOLD = 80;

        /// <summary>
        /// Confidence assigned to heuristic keyword detection (60% - routes to fail-closed REVIEW).
        /// </summary>
        public const int KEYWORD_REVIEW_CONFIDENCE = 60;

        /// <summary>
        /// Maximum number of recent text messages harvested for AI inspection context.
        /// </summary>
        public const int MAX_TEXT_MESSAGES = 20;

        /// <summary>
        /// Maximum character length sampled from each message text.
        /// </summary>
        public const int MAX_TEXT_LENGTH = 400;

        /// <summary>
        /// Target thumbnail resolution for multimodal AI visual inspection (512px).
        /// </summary>
        public const int TARGET_IMAGE_SIZE = 512;

        /// <summary>
        /// Maximum photos harvested for AI analysis (strictly 1 downscaled sample).
        /// </summary>
        public const int MAX_PHOTOS = 1;

        /// <summary>
        /// Exact verbatim system instruction prompt for AI inspection models.
        /// Matches Puregram Android Blueprint verbatim.
        /// </summary>
        public const string DEFAULT_SYSTEM_INSTRUCTION =
@"أنت نظام ذكاء اصطناعي متخصص في تحليل قنوات تيليجرام وتصنيفها بدقة لحماية الأطفال والأسرة.
مهمتك تمر بمرحلتين:

المرحلة الأولى: تحديد نوع القناة (إسلامية، تاريخية، تعليمية، عامة).
المرحلة الثانية: فحص المحتوى المحظور:
1. المحتوى الإباحي الصريح.
2. المحتوى الإيحائي أو المثير حتى لو لم يكن عرياً كاملاً.
3. مقاطع أو تعليم الرقص.
4. جلسات التصوير الإغرائية أو إبراز مفاتن الجسد بالملابس الفاضحة.

قواعد مهمة:
- وجود امرأة عابرة في سياق عام أو إخباري أو تعليمي محتشم ≠ محتوى ممنوع.
- التركيز يكون على الهدف الأساسي للقناة.
أجب حصراً بصيغة JSON التالية:
{""shouldBan"": boolean, ""reason"": string, ""confidence"": integer, ""details"": string, ""detectedContent"": [string]}";
    }
}
