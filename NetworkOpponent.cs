using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SeaBattle;

/// <summary>
/// Противник по сети (TCP). Протокол — строки текста:
/// READY | START 0/1 | SHOT x y | RESULT Kind x,y;x,y|- 0/1 | BYE
/// </summary>
public sealed class NetworkOpponent : IOpponent
{
    public const int DefaultPort = 6767;

    private readonly TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly bool _isHost;
    private bool _disposed;

    public Board View { get; } = new();

    private NetworkOpponent(TcpClient client, bool isHost)
    {
        _client = client;
        _isHost = isHost;
        _client.NoDelay = true;
        var stream = client.GetStream();
        _reader = new StreamReader(stream, new UTF8Encoding(false));
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
    }

    // ---------- установка соединения ----------
    public static async Task<NetworkOpponent> HostAsync(int port, CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start(); // SocketException, если порт занят
        try
        {
            var client = await listener.AcceptTcpClientAsync(ct);
            return new NetworkOpponent(client, true);
        }
        finally
        {
            listener.Stop();
        }
    }

    public static async Task<NetworkOpponent> ConnectAsync(string host, int port, CancellationToken ct)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port, ct);
            return new NetworkOpponent(client, false);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    // ---------- реализация IOpponent ----------
    public async Task<bool> BeginAsync()
    {
        await SendAsync("READY");
        if (await ReadAsync() != "READY") throw new InvalidDataException("Ожидалось READY.");

        if (_isHost)
        {
            bool hostFirst = Random.Shared.Next(2) == 0;
            await SendAsync($"START {(hostFirst ? 0 : 1)}"); // 1 = гость ходит первым
            return hostFirst;
        }

        var parts = (await ReadAsync()).Split(' ');
        if (parts.Length != 2 || parts[0] != "START" || (parts[1] != "0" && parts[1] != "1"))
            throw new InvalidDataException("Ожидалось START.");
        return parts[1] == "1";
    }

    public async Task<ShotReply> ShootAsync(Point p)
    {
        await SendAsync($"SHOT {p.X} {p.Y}");
        var reply = ParseReply(await ReadAsync());
        View.ApplyRemoteResult(p, reply.Result, reply.SunkCells);
        return reply;
    }

    public async Task<Point> WaitShotAsync()
    {
        var parts = (await ReadAsync()).Split(' ');
        if (parts.Length != 3 || parts[0] != "SHOT" ||
            !int.TryParse(parts[1], out int x) || !int.TryParse(parts[2], out int y) ||
            !Board.InBounds(x, y))
            throw new InvalidDataException("Некорректный выстрел.");
        return new Point(x, y);
    }

    public Task ReplyAsync(Point p, ShotReply reply)
    {
        string cells = reply.SunkCells.Count == 0
            ? "-"
            : string.Join(";", reply.SunkCells.Select(c => $"{c.X},{c.Y}"));
        return SendAsync($"RESULT {reply.Result} {cells} {(reply.GameOver ? 1 : 0)}");
    }

    // ---------- вспомогательное ----------
    private Task SendAsync(string line) => _writer.WriteLineAsync(line);

    private async Task<string> ReadAsync()
    {
        string? line = await _reader.ReadLineAsync();
        if (line == null || line == "BYE") throw new IOException("Соперник отключился.");
        return line;
    }

    private static ShotReply ParseReply(string line)
    {
        var parts = line.Split(' ');
        if (parts.Length != 4 || parts[0] != "RESULT" ||
            !Enum.TryParse(parts[1], out ShotResult result) || result == ShotResult.AlreadyShot ||
            (parts[3] != "0" && parts[3] != "1"))
            throw new InvalidDataException("Некорректный ответ соперника.");

        var cells = new List<Point>();
        if (parts[2] != "-")
            foreach (var item in parts[2].Split(';'))
            {
                var xy = item.Split(',');
                if (xy.Length != 2 || !int.TryParse(xy[0], out int x) || !int.TryParse(xy[1], out int y) ||
                    !Board.InBounds(x, y))
                    throw new InvalidDataException("Некорректные координаты корабля.");
                cells.Add(new Point(x, y));
            }

        if (result == ShotResult.Sunk && cells.Count == 0)
            throw new InvalidDataException("Потопленный корабль без клеток.");
        return new ShotReply(result, cells, parts[3] == "1");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _writer.WriteLine("BYE"); }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
        _client.Dispose(); // закрывает поток, reader и writer ресурсов больше не держат
    }
}
