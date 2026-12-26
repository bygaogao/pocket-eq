using System.Globalization;

namespace PocketEQ
{
    // One language per process. Translate only application labels. File contents,
    // slot names and user-entered text are values, never lookup keys.
    internal static partial class Lang
    {
        internal static volatile bool English;
        internal static bool UseEnglishByDefault
        {
            get { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh"; }
        }

        internal static string T(string key)
        {
            string value;
            return English && key!=null && Labels.TryGetValue(key,out value) ? value : key;
        }

        internal static string F(string pattern,params object[] values)
        {
            return string.Format(CultureInfo.InvariantCulture,T(pattern),values);
        }
    }
}
