using StillDeep.Examples.Cinema.Shell;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>The tickets opened again from an invoice while the reader still shows the first PDF.</summary>
public sealed class TicketFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "stilldeep-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Tickets_open_again_while_the_reader_locks_the_first_fileAsync()
    {
        FileInfo first = await TicketFile.WriteAsync(_folder, "RE1", [1, 2, 3]);
        await using FileStream reader = new(first.FullName, FileMode.Open, FileAccess.Read, FileShare.Read);

        FileInfo second = await TicketFile.WriteAsync(_folder, "RE1", [1, 2]);

        Assert.NotEqual(first.FullName, second.FullName);
        Assert.Equal([1, 2], await File.ReadAllBytesAsync(second.FullName));
    }

    [Fact]
    public async Task Closed_files_of_the_same_invoice_are_removedAsync()
    {
        FileInfo first = await TicketFile.WriteAsync(_folder, "RE1", [1]);
        FileInfo other = await TicketFile.WriteAsync(_folder, "RE2", [2]);
        FileInfo second = await TicketFile.WriteAsync(_folder, "RE1", [3]);

        Assert.False(File.Exists(first.FullName));
        Assert.True(File.Exists(other.FullName));
        Assert.True(File.Exists(second.FullName));
    }
}
