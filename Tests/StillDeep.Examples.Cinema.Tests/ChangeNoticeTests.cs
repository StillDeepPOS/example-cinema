using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Views;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>
/// A text box tells of a change after the code that wrote it has moved on: what the screen writes itself must
/// not pass for a gesture of the employee.
/// </summary>
[Collection("Avalonia")]
public sealed class ChangeNoticeTests
{
    [Fact]
    public async Task A_name_searched_with_Enter_keeps_its_resultsAsync()
    {
        Product soap = new() { ProductId = "90", DisplayName = "Savon", ProductKind = "restaurant" };
        PostScreenTests.FakeLink link = Playhouse.Open()
            .Reply<ScanSubmitRequest, ScanResult>(_ => new ScanResult { Code = "sav", Matches = { soap } });
        await OnDeskAsync(link, "Casse-croûte", async shell =>
        {
            TextBox box = shell.GetVisualDescendants().OfType<SaleView>().Single().FindControl<TextBox>("ScanBox")!;
            box.Text = "sav";
            await Task.Delay(600);
            int searches = link.Calls<SearchProductsRequest>();
            box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await PostScreenTests.Eventually(() => link.Calls<ScanSubmitRequest>() == 1);
            // Past the pause after which a typed name filters the items.
            await Task.Delay(600);
            Assert.Empty(link.Requests.OfType<SearchProductsRequest>().Skip(searches).Select(request => request.Query));
        });
    }

    private static async Task OnDeskAsync(PostScreenTests.FakeLink link, string tab, Func<MainShell, Task> check)
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(ShowScreensTests.Headless));
        await session.Dispatch(async () =>
        {
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions
            {
                PostLabel = "Test",
                Culture = Lang.French.Culture,
                Context = SynchronizationContext.Current,
            });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            MainShell shell = new(new PosContext(Lang.French, screen, cart) { Design = Concession.Program.Design });
            shell.Show();
            await PostScreenTests.Eventually(() => shell.FindControl<Panel>("TabViews")!.Children.Count > 0);
            await Tab(shell, tab);
            try
            {
                await check(shell);
            }
            finally
            {
                shell.Close();
                await SettleAsync();
            }
            return true;
        }, CancellationToken.None);
    }

    private static async Task Tab(MainShell shell, string name)
    {
        shell.FindControl<StackPanel>("TabBar")!.Children.OfType<Button>()
            .Single(button => ((Panel)button.Content!).Children.OfType<TextBlock>().First().Text == name)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await SettleAsync();
    }

    private static async Task SettleAsync()
    {
        for (int i = 0; i < 6; i++)
        {
            await Task.Delay(60);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
