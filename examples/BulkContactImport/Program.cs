using Pinlyx;
using Pinlyx.Models;

// Stream every contact in the workspace, on demand, across cursor pages.
// Useful for mirroring Pinlyx contacts to another system, exporting to CSV, etc.

var apiKey = Environment.GetEnvironmentVariable("PINLYX_API_KEY")
    ?? throw new InvalidOperationException("Set PINLYX_API_KEY.");

var client = new PinlyxClient(apiKey);

var sw = System.Diagnostics.Stopwatch.StartNew();
var total = 0;
var telegram = 0;
var twitter = 0;

await foreach (var contact in client.Contacts.StreamAllAsync(pageSize: 100))
{
    total++;
    if (contact.Platform == Platform.Telegram) telegram++;
    else if (contact.Platform == Platform.Twitter) twitter++;

    if (total % 250 == 0)
        Console.WriteLine($"  processed {total,6} contacts in {sw.Elapsed.TotalSeconds:F1}s …");
}

Console.WriteLine($"\nDone — {total} contact(s) in {sw.Elapsed.TotalSeconds:F1}s.");
Console.WriteLine($"  telegram: {telegram}");
Console.WriteLine($"  twitter : {twitter}");
