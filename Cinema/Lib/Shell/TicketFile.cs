namespace StillDeep.Examples.Cinema.Shell;

/// <summary>The PDF of a sale's tickets, written for the system's PDF reader to open.</summary>
internal static class TicketFile
{
    /// <summary>
    /// A new file at each opening: a reader such as Acrobat locks the one it shows, and after a refund the old tickets must
    /// not come back. Earlier files of the same invoice are removed, except one still open.
    /// </summary>
    internal static async Task<FileInfo> WriteAsync(string folder, string receiptNumber, byte[] pdf)
    {
        Directory.CreateDirectory(folder);
        foreach (string earlier in Directory.EnumerateFiles(folder, receiptNumber + "-*.pdf"))
        {
            try
            {
                File.Delete(earlier);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Still open in the reader: removed next time.
            }
        }
        FileInfo file = new(Path.Combine(folder, $"{receiptNumber}-{Guid.NewGuid().ToString("N")[..8]}.pdf"));
        await File.WriteAllBytesAsync(file.FullName, pdf);
        return file;
    }
}
