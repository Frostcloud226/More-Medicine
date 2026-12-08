using System;
using System.Collections.Generic;

namespace more_medicine.Core
{
    /// <summary>
    /// 非物品词条（新增药液的名称 / 说明等）的统一注入点。
    /// <see cref="ItemRegistrar.EnsureLocalesAll"/> 会在每次 <c>Locale.LoadLanguage</c> 之后
    /// 调用 <see cref="Apply"/>，把这些词条写进 <c>lang.other</c>；
    /// 因此切换语言、重开世界都不需要额外补丁。
    /// </summary>
    public static class LocaleExtras
    {
        private static readonly Dictionary<string, string> zh =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> en =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>登记一条中英双语词条；任一侧传空则跳过该侧。</summary>
        public static void Add(string key, string zhText, string enText)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            if (!string.IsNullOrEmpty(zhText))
            {
                zh[key] = zhText;
            }

            if (!string.IsNullOrEmpty(enText))
            {
                en[key] = enText;
            }
        }

        /// <summary>把已登记的词条写入当前语言。语言尚未加载时静默跳过。</summary>
        public static void Apply()
        {
            Language lang = Locale.currentLang;
            if (lang == null || lang.other == null)
            {
                return;
            }

            bool chinese = Locale.currentLangName != null && Locale.currentLangName.StartsWith("zh");
            Dictionary<string, string> table = chinese ? zh : en;
            foreach (KeyValuePair<string, string> pair in table)
            {
                lang.other[pair.Key] = pair.Value;
            }
        }
    }
}
