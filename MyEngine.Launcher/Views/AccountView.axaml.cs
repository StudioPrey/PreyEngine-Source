using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MyEngine.Launcher.Services;

namespace MyEngine.Launcher.Views;

public partial class AccountView : UserControl
{
    private string? _token;
    private Bitmap? _image;
    private CancellationTokenSource? _pairing;

    public AccountView()
    {
        InitializeComponent();
        VersionText.Text = typeof(AccountView).Assembly.GetName().Version?.ToString(3);
        Card.PlacementTarget = AvatarButton;
        Loaded += Restore;
    }

    private void OpenAccount(object? sender, RoutedEventArgs args) => Card.IsOpen = true;

    private void Message(string message)
    {
        StatusText.Text = message;
        StatusText.IsVisible = message.Length > 0;
    }

    private async void Restore(object? sender, RoutedEventArgs args)
    {
        Loaded -= Restore;
        try
        {
            _token = AccountVault.Load();
            if (_token != null) await LoadAccount();
        }
        catch { Message("Saved session unavailable. Sign in again."); }
    }

    private async void Act(object? sender, RoutedEventArgs args)
    {
        if (_pairing != null) { _pairing.Cancel(); return; }
        if (_token != null && Details.IsVisible)
        {
            ActionButton.IsEnabled = false;
            try
            {
                await AccountService.Logout(_token);
                Reset();
                Message("");
            }
            catch { Message("Sign-out failed. Check your connection and retry."); }
            finally { ActionButton.IsEnabled = true; }
            return;
        }
        await LoadAccount();
    }

    private async Task LoadAccount()
    {
        ActionButton.IsEnabled = false;
        try
        {
            if (_token == null)
            {
                _pairing = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                Message("Starting sign-in…");
                ActionButton.Content = "Cancel";
                ActionButton.IsEnabled = true;
                _token = await AccountService.Pair(code =>
                {
                    PairCode.Text = code;
                    PairCode.IsVisible = true;
                    Message("Enter this code at easyprey.ir within 5 minutes. Keep it private.");
                }, _pairing.Token);
                ActionButton.IsEnabled = false;
                PairCode.IsVisible = false;
            }
            Message("Loading account…");
            var profile = await AccountService.Profile(_token, CancellationToken.None);
            TitleText.Text = profile.Username;
            Initial.Text = StringInfo.GetNextTextElement(profile.Username).ToUpperInvariant();
            Guest.IsVisible = false;
            License.Text = profile.License;
            Duration.Text = Membership(profile.Joined);
            Details.IsVisible = true;
            Message("");
            try { AccountVault.Save(_token); }
            catch { Message("Could not remember this account on this device."); }
            try
            {
                _image = await AccountService.Photo(profile.Avatar, CancellationToken.None);
                if (_image != null)
                {
                    Initial.IsVisible = false;
                    Photo.Fill = new ImageBrush(_image) { Stretch = Stretch.UniformToFill };
                }
            }
            catch { /* Keep the initial when the photo is unavailable. */ }
        }
        catch (UnauthorizedAccessException)
        {
            Reset();
            Message("Session expired. Sign in again.");
        }
        catch (OperationCanceledException) when (_pairing?.IsCancellationRequested == true)
        {
            Message("Pairing ended. Start again for a new code.");
        }
        catch (TimeoutException) { Message("Code expired. Please try again."); }
        catch { Message("Could not reach EasyPrey. Check your connection and try again."); }
        finally
        {
            _pairing?.Dispose();
            _pairing = null;
            PairCode.IsVisible = false;
            ActionButton.Content = Details.IsVisible ? "Sign out" : _token == null ? "Sign in with EasyPrey" : "Retry";
            ActionButton.IsEnabled = true;
        }
    }

    private static string Membership(string joined)
    {
        if (!DateOnly.TryParseExact(joined, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            return "Unavailable";
        var days = Math.Max(0, DateOnly.FromDateTime(DateTime.Today).DayNumber - start.DayNumber);
        return days switch { 0 => "Joined today", 1 => "1 day", _ => $"{days:N0} days" };
    }

    private void Reset()
    {
        _token = null;
        TitleText.Text = "EasyPrey account";
        Details.IsVisible = false;
        Guest.IsVisible = Initial.IsVisible = true;
        Initial.Text = "";
        Photo.Fill = null;
        _image?.Dispose();
        _image = null;
        ActionButton.Content = "Sign in with EasyPrey";
        try { AccountVault.Clear(); } catch (IOException) { }
    }
}
