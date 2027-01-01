using System.Windows;

namespace SourceCode2OneText.Services
{
    public class LanguageService
    {
        /// <summary>
        /// アプリの表示言語を切り替える
        /// </summary>
        public void SetLanguage(string language)
        {
            // 不正な言語指定は日本語にする
            if (language != "ja" && language != "en")
            {
                language = "ja";
            }

            // 現在の言語リソースを削除
            var dictionaries =
                Application.Current.Resources.MergedDictionaries;

            var oldDictionaries = dictionaries
                .Where(dictionary =>
                    dictionary.Source != null &&
                    dictionary.Source.OriginalString.Contains(
                        "/Resources/Strings.",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var dictionary in oldDictionaries)
            {
                dictionaries.Remove(dictionary);
            }

            // 新しい言語リソースを追加
            var newDictionary = new ResourceDictionary
            {
                Source = new Uri(
                    $"pack://application:,,,/Resources/Strings.{language}.xaml",
                    UriKind.Absolute)
            };

            dictionaries.Add(newDictionary);
        }
    }
}