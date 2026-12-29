using Avalonia.Threading;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell;

/// <summary>
/// A screen that several posts change at the same time (the showings and what is left of them): read again every 30 seconds while
/// it is shown, and after each of its gestures.
/// </summary>
public abstract class RefreshingView : PosView
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    private bool _loading;
    private bool _again;

    /// <summary>Refusal of the last timed reading: said once, not every 30 seconds.</summary>
    private string? _told;

    protected RefreshingView(PosContext context) : base(context)
    {
        _timer.Tick += async (_, _) => await ReadAsync(timed: true);
    }

    /// <summary>Reads what the screen shows, then draws it. A refusal is thrown: the caller tells it.</summary>
    protected abstract Task LoadAsync();

    public override async Task ShownAsync()
    {
        _timer.Start();
        await ReloadAsync();
        // What is added to the sale from here joins the one left open on this post, not a new one.
        await Cart.RestoreAsync();
    }

    public override void Hidden() => _timer.Stop();

    /// <summary>Reads again; asked during a reading, it runs once more after it, with the choices made meanwhile.</summary>
    protected Task ReloadAsync() => ReadAsync(timed: false);

    private async Task ReadAsync(bool timed)
    {
        if (_loading)
        {
            _again |= !timed;
            return;
        }
        _loading = true;
        try
        {
            do
            {
                _again = false;
                await LoadAsync();
            }
            while (_again);
            _told = null;
        }
        catch (RpcException ex)
        {
            string refusal = Screen.Explain(ex);
            if (!timed || refusal != _told) Notice(refusal);
            _told = refusal;
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>A gesture of the screen: a refusal is told as a notice.</summary>
    protected async Task RunAsync(Func<Task> gesture)
    {
        ArgumentNullException.ThrowIfNull(gesture);
        try
        {
            await gesture();
        }
        catch (RpcException ex)
        {
            Notice(Screen.Explain(ex));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Stop();
        base.Dispose(disposing);
    }
}
