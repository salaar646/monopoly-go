using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Net;
using Kitekiln;

// Local developer harness. Each WebSocket owns a separate practice island.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var assets = Path.GetFullPath("../../Assets/Kitekiln/Resources", app.Environment.ContentRootPath);
app.UseWebSockets();
app.MapGet("/", () => Results.File(Path.Combine(app.Environment.ContentRootPath, "index.html"), "text/html"));
foreach (var file in Directory.GetFiles(assets, "*.png"))
    app.MapGet("/" + Path.GetFileName(file), () => Results.File(file, "image/png"));
app.MapGet("/game", async (HttpContext ctx) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
    using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
    var screen = new GameScreen(new GameSession(new Profile(), new Random(), new PvPManager()));
    var clock = Stopwatch.StartNew();
    byte[] input = new byte[64];
    while (socket.State == System.Net.WebSockets.WebSocketState.Open)
    {
        var message = await socket.ReceiveAsync(input.AsMemory(), ctx.RequestAborted);
        if (message.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
        if (!message.EndOfMessage) break;
        var xy = Encoding.UTF8.GetString(input, 0, message.Count).Split(',');
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        screen.Game.Tick((float)clock.Elapsed.TotalSeconds, now);
        clock.Restart();
        if (xy.Length == 2 && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int y))
            screen.Tap(x, y, now);
        var canvas = new SvgCanvas();
        screen.Draw(canvas, now);
        string data = screen.Game.Phase + "|" + canvas.Content;
        await socket.SendAsync(Encoding.UTF8.GetBytes(data).AsMemory(),
            System.Net.WebSockets.WebSocketMessageType.Text, true, ctx.RequestAborted);
    }
});
app.Run("http://127.0.0.1:5177");

sealed class SvgCanvas : ICanvas
{
    public readonly StringBuilder Content = new();
    public void Box(float x, float y, float w, float h, float r, string color) =>
        Content.Append($"<rect x='{x}' y='{y}' width='{w}' height='{h}' rx='{r}' fill='{color}'/>");
    public void Text(float x, float y, int size, string color, string text) =>
        Content.Append($"<text x='{x}' y='{y}' fill='{color}' font-size='{size}'>{WebUtility.HtmlEncode(text)}</text>");
    public void Icon(float x, float y, float size, string asset) =>
        Content.Append($"<image x='{x-size/2}' y='{y-size/2}' width='{size}' height='{size}' href='/{asset}.png'/>");
}
