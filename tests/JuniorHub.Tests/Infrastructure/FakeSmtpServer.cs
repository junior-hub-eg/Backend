using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// A tiny SMTP server on localhost that accepts every message and keeps it, so tests can check what the API really
/// sends over SMTP. Plain SMTP only (no TLS, no auth).
/// </summary>
public sealed partial class FakeSmtpServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();

    public FakeSmtpServer()
    {
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public ConcurrentQueue<ReceivedMail> Mails { get; } = new();

    public ReceivedMail? LastTo(string address) => Mails.LastOrDefault(m => m.To.Contains(address, StringComparison.OrdinalIgnoreCase));

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { _ = HandleAsync(await _listener.AcceptTcpClientAsync(_stop.Token)); }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using var _ = client;
        var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };

        string from = "", to = "";
        await writer.WriteLineAsync("220 fake-smtp ready");
        while (await reader.ReadLineAsync() is { } line)
        {
            var command = line.Length >= 4 ? line[..4].ToUpperInvariant() : line.ToUpperInvariant();
            switch (command)
            {
                case "EHLO":
                    await writer.WriteLineAsync("250-fake-smtp");
                    await writer.WriteLineAsync("250 OK");
                    break;
                case "MAIL": from = line; await writer.WriteLineAsync("250 OK"); break;
                case "RCPT": to = line; await writer.WriteLineAsync("250 OK"); break;
                case "DATA":
                    await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                    var data = new StringBuilder();
                    while (await reader.ReadLineAsync() is { } dataLine && dataLine != ".")
                        data.AppendLine(dataLine.StartsWith("..") ? dataLine[1..] : dataLine);
                    Mails.Enqueue(new ReceivedMail(from, to, data.ToString()));
                    await writer.WriteLineAsync("250 OK queued");
                    break;
                case "QUIT": await writer.WriteLineAsync("221 Bye"); return;
                default: await writer.WriteLineAsync("250 OK"); break;
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }

    public sealed partial record ReceivedMail(string From, string To, string Data)
    {
        /// <summary>The 6-digit code in the body, with quoted-printable soft line breaks undone.</summary>
        public string? Code => CodePattern().Match(Data.Replace("=\r\n", "")).Value is { Length: 6 } code ? code : null;

        [GeneratedRegex(@"(?<=\bis )\d{6}\b")]
        private static partial Regex CodePattern();
    }
}
