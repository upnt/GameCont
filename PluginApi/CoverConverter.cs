using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameCont;

/// <summary>URL またはファイルパスからカバー画像を読み込む（読み込み結果はキャッシュ）</summary>
public class CoverConverter : IValueConverter
{
    static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// https の URL と、この PC 上の画像ファイルだけを許可する。
    /// http は盗聴・改ざんされうるため、UNC パス（\\server\share）は SMB 接続で Windows の認証情報が送られるため拒否する。
    /// </summary>
    public static bool TryGetAllowedUri(string source, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (!Uri.TryCreate(source.Trim().Trim('"'), UriKind.Absolute, out var parsed)) return false;

        var allowed = parsed.Scheme == Uri.UriSchemeHttps
                      || (parsed.IsFile && !parsed.IsUnc && File.Exists(parsed.LocalPath));
        if (allowed) uri = parsed;
        return allowed;
    }

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string source || string.IsNullOrWhiteSpace(source)) return null;
        if (Cache.TryGetValue(source, out var cached)) return cached;

        ImageSource? image = null;
        try
        {
            if (TryGetAllowedUri(source, out var uri))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = uri;
                bitmap.DecodePixelWidth = 464;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                image = bitmap;
            }
        }
        catch
        {
            // 読めない画像はプラットフォーム色＋アイコン表示にフォールバック
        }
        Cache[source] = image;
        return image;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
