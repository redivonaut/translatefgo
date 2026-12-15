
using System;
using System.Threading.Tasks;
using Xamarin.Essentials;
using Xamarin.Forms;

namespace RayshiftTranslateFGO.Util
{
    public class UIFunctions
    {
        public static void SetLocale(string language = "")
        {
            Preferences.Set("Language", language);
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo(language); 
            System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(language);
        }
        public static string GetResourceString(string key)
        {
            return AppResources.ResourceManager.GetString(key);
        }

        /// <summary>
        /// Shizuku file operations fail with an unhelpful exception once the user-service
        /// binder dies. Treat those as a connection problem, not an internal app error.
        /// </summary>
        public static bool IsShizukuBinderError(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                var message = current.Message;
                if (string.IsNullOrEmpty(message)) continue;
                if (message.IndexOf("binder dead", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    message.IndexOf("via Shizuku", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    message.IndexOf("with Shizuku", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        public static async Task ShowErrorAsync(Page page, Exception ex)
        {
            if (IsShizukuBinderError(ex))
            {
                await page.DisplayAlert(AppResources.Warning, AppResources.ShizukuConnectFailure, AppResources.OK);
                return;
            }

            await page.DisplayAlert(AppResources.InternalError,
                string.Format(AppResources.InternalErrorDetails, ex.ToString()), AppResources.OK);
        }
    }
}
