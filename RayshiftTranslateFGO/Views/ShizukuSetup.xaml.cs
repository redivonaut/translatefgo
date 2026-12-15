using RayshiftTranslateFGO.Services;
using RayshiftTranslateFGO.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sentry;
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.Xaml;

namespace RayshiftTranslateFGO.Views
{
    [XamlCompilation(XamlCompilationOptions.Compile)]
    public partial class ShizukuSetupPage : ContentPage
    {
        // Binding is asynchronous and may never call back (e.g. a dead or incompatible
        // Shizuku binder). Never leave the user on a screen that appears to do nothing.
        private const int BindTimeoutMs = 10000;
        private const int BindRetryMs = 1000;
        private const int PollIntervalMs = 500;

        private bool _shizukuCheckRunning;
        private bool _setupCompleted;

        public ShizukuSetupPage(bool needToLoadMain = false)
        {
            InitializeComponent();
            _needToLoadPage = needToLoadMain;
            BindingContext = App.GetViewModel<ShizukuSetupViewModel>();

            NavigationPage.SetHasNavigationBar(this, false);
            MessagingCenter.Subscribe<Application>(Xamarin.Forms.Application.Current, "return_to_main_page_shizuku", (sender) =>
            {
                Device.BeginInvokeOnMainThread(async () => await ReturnToMainPage());
            });

            ShizukuCheckButton.Command = new Command(async () => await ShizukuCheck());
        }

        private bool _needToLoadPage = false;

        public void Unsubscribe()
        {
            MessagingCenter.Unsubscribe<Application>(Xamarin.Forms.Application.Current, "return_to_main_page_shizuku");
        }

        public async Task ReturnToMainPage()
        {
            Unsubscribe();
            MessagingCenter.Send(Xamarin.Forms.Application.Current, "return_to_main_page");
            IReadOnlyList<Page> navStack = Navigation.NavigationStack;


            if (navStack.Count == 0)
            {
                await Navigation.PushAsync(new MainPage());
                await Navigation.PopToRootAsync(true);
            }
            else
            {
                Navigation.InsertPageBefore(new MainPage(), this);
                await Navigation.PopAsync(true);
            }

        }

        public async Task ShizukuCheck()
        {
            // Ignore repeated taps while a check is already in progress; a second bind
            // request can replace a pending connection and make the first one stale.
            if (_shizukuCheckRunning) return;

            _shizukuCheckRunning = true;
            _setupCompleted = false;
            ShizukuCheckButton.IsEnabled = false;
            SetStatus(AppResources.ShizukuLoading);

            var intentService = DependencyService.Get<IIntentService>();
            try
            {
                if (!intentService.IsShizukuAvailable())
                {
                    intentService.MakeToast(AppResources.ShizukuNotInstalled);
                    SetStatus(AppResources.ShizukuNotInstalled);
                    return;
                }

                if (intentService.IsShizukuServiceBound())
                {
                    await CompleteShizukuSetup();
                    return;
                }

                intentService.CheckShizukuPerm(true);

                // Poll for the binder instead of relying only on the "shizuku_bound"
                // message: if binding fails the callback never arrives and the old
                // code left the user stuck here with no feedback at all.
                var waited = 0;
                var retried = false;
                while (waited < BindTimeoutMs && !intentService.IsShizukuServiceBound())
                {
                    await Task.Delay(PollIntervalMs);
                    waited += PollIntervalMs;

                    if (!retried && waited >= BindRetryMs && intentService.IsShizukuAvailable())
                    {
                        retried = true;
                        intentService.CheckShizukuPerm(true);
                    }
                }

                if (intentService.IsShizukuServiceBound())
                {
                    await CompleteShizukuSetup();
                    return;
                }

                intentService.MakeToast(AppResources.ShizukuConnectFailure);
                SetStatus(AppResources.ShizukuConnectFailure);
            }
            catch (Exception ex)
            {
                SentrySdk.CaptureException(ex);
                DependencyService.Get<IIntentService>()?.MakeToast(AppResources.ShizukuConnectFailure);
                SetStatus(AppResources.ShizukuConnectFailure);
            }
            finally
            {
                // The page may already have been popped by a successful setup.
                if (!_setupCompleted)
                {
                    ShizukuCheckButton.IsEnabled = true;
                }
                _shizukuCheckRunning = false;
            }
        }

        private async Task CompleteShizukuSetup()
        {
            _setupCompleted = true;
            SetStatus("");
            DependencyService.Get<IIntentService>().MakeToast(AppResources.Android11SetupSuccessful);
            Preferences.Set("UseShizuku", true);
            Preferences.Set("DefaultFSMode", "Shizuku");
            Preferences.Set("IsAccessUpgraded", 0);
            await ReturnToMainPage();
        }

        private void SetStatus(string message)
        {
            if (StatusLabel == null) return;
            StatusLabel.Text = message;
            StatusLabel.IsVisible = !string.IsNullOrEmpty(message);
        }
    }
}
