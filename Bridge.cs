using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GlowBar;

/// <summary>
/// Conversa com a extensão do GlowBar no navegador (YouTube Music e SoundCloud) por um WebSocket em 127.0.0.1.
/// A extensão manda a fila da aba que está tocando; o app manda "tocar o item N".
/// </summary>
sealed class Bridge
{
    public const int Port = 38520;
    static readonly JavaScriptSerializer json = new() { MaxJsonLength = int.MaxValue };
    readonly Action<Action> ui;
    readonly SemaphoreSlim sending = new(1, 1); // o WebSocket aceita um envio por vez
    HttpListener http;
    WebSocket sock;

    public TrackList List { get; private set; } // última fila recebida
    public bool Connected => sock?.State == WebSocketState.Open;
    /// <summary>Versão da extensão conectada; nula = versão antiga, que não dizia a versão.</summary>
    public string ExtVersion { get; private set; }
    /// <summary>Versão da extensão que vai dentro deste exe.</summary>
    public static readonly string Current = EmbeddedVersion();
    public bool Outdated => Connected && (ExtVersion == null || Parse(ExtVersion) < Parse(Current));
    static Version Parse(string v) => Version.TryParse(v, out var r) ? r : new Version(0, 0);
    readonly HashSet<string> askedReload = new();

    /// <summary>Pasta de onde o navegador carrega a extensão (a mesma do botão "Instalar extensão").</summary>
    public static string Folder => Path.Combine(Installer.Dir, "extension");

    static string EmbeddedVersion()
    {
        using var r = new StreamReader(typeof(Bridge).Assembly.GetManifestResourceStream("extension/manifest.json"));
        return json.Deserialize<Dictionary<string, object>>(r.ReadToEnd())["version"] as string;
    }

    /// <summary>Grava os arquivos da extensão na pasta.</summary>
    public static void Extract()
    {
        Directory.CreateDirectory(Folder);
        var asm = typeof(Bridge).Assembly;
        foreach (var res in asm.GetManifestResourceNames())
        {
            if (!res.StartsWith("extension/")) continue;
            using var src = asm.GetManifestResourceStream(res);
            using var dst = File.Create(Path.Combine(Folder, res.Substring(10)));
            src.CopyTo(dst);
        }
    }
    public event Action Changed;                // sempre na thread da UI

    public Bridge(Action<Action> runOnUi) { ui = runOnUi; }

    public void Start()
    {
        http = new HttpListener();
        http.Prefixes.Add($"http://127.0.0.1:{Port}/");
        try { http.Start(); } catch { return; } // porta ocupada: sem extensão, o resto funciona
        // a extensão já foi instalada antes: deixa a pasta com a versão deste exe, para o navegador pegar ao recarregar
        try { if (Directory.Exists(Folder)) Extract(); } catch { }
        Accept();
    }

    async void Accept()
    {
        while (http.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await http.GetContextAsync(); } catch { return; }
            Serve(ctx);
        }
    }

    async void Serve(HttpListenerContext ctx)
    {
        // só extensões: um site aberto no navegador manda Origin https://..., e é recusado
        string origin = ctx.Request.Headers["Origin"] ?? "";
        if (!ctx.Request.IsWebSocketRequest || !(origin.StartsWith("chrome-extension://") || origin.StartsWith("moz-extension://")))
        {
            ctx.Response.StatusCode = 403;
            ctx.Response.Close();
            return;
        }
        WebSocket ws;
        try { ws = (await ctx.AcceptWebSocketAsync(null)).WebSocket; } catch { return; }
        var old = sock;
        sock = ws;
        old?.Abort(); // uma extensão por vez: a conexão mais nova vale
        ui(() => { ExtVersion = null; Changed?.Invoke(); });
        KeepAlive(ws);

        var buf = new byte[64 * 1024];
        var msg = new MemoryStream();
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None);
                if (r.MessageType == WebSocketMessageType.Close) break;
                msg.Write(buf, 0, r.Count);
                if (!r.EndOfMessage) continue;
                string text = Encoding.UTF8.GetString(msg.ToArray());
                msg.SetLength(0);
                ui(() => OnMessage(text));
            }
        }
        catch { } // navegador fechou
        if (sock == ws) ui(() => { List = null; Changed?.Invoke(); });
    }

    /// <summary>Mensagem a cada 20 s: mantém acordado o service worker da extensão (o Chrome dorme ele após 30 s parado).</summary>
    async void KeepAlive(WebSocket ws)
    {
        while (ws.State == WebSocketState.Open)
        {
            await Task.Delay(20000);
            await Send(ws, new Dictionary<string, object> { ["type"] = "ping" });
        }
    }

    async Task Send(WebSocket ws, object m)
    {
        if (ws?.State != WebSocketState.Open) return;
        var data = Encoding.UTF8.GetBytes(json.Serialize(m));
        await sending.WaitAsync();
        try { await ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None); }
        catch { }
        finally { sending.Release(); }
    }

    void OnMessage(string text)
    {
        Dictionary<string, object> m;
        try { m = json.Deserialize<Dictionary<string, object>>(text); } catch { return; } // mensagem estranha: ignora
        string type = m != null && m.TryGetValue("type", out var t) ? t as string : null;
        if (type != "queue" && type != "hello") return;
        if (m.TryGetValue("v", out var v) && v is string ver) ExtVersion = ver;
        if (type == "queue") List = Parse(m);
        // extensão velha e a pasta já atualizada: pede para ela se recarregar sozinha (as versões novas sabem; uma vez por versão)
        if (Outdated && askedReload.Add(ExtVersion ?? "")) _ = Send(sock, new Dictionary<string, object> { ["type"] = "reload" });
        Changed?.Invoke();
    }

    /// <summary>Converte a mensagem da extensão. Separado para o autoteste.</summary>
    public static TrackList Parse(Dictionary<string, object> m)
    {
        string S(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v as string : null;
        var items = m.TryGetValue("items", out var v) && v is IEnumerable e ? e.OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
        if (items.Count == 0 && string.IsNullOrEmpty(S(m, "now"))) return null; // aba fechada ou nada tocando
        var list = new TrackList
        {
            Service = S(m, "service") == "soundcloud" ? "SoundCloud" : "YouTube Music",
            Name = S(m, "name"),
            Now = S(m, "now"),
            Items = items.Take(500).Select(i => new Song { Title = S(i, "title") ?? "", Artist = S(i, "artist") ?? "" }).ToList(),
            Shuffle = m.TryGetValue("shuffle", out var sh) ? sh as bool? : null,
            Repeat = m.TryGetValue("repeat", out var rp) && rp is int r ? r : 0,
        };
        list.Current = items.FindIndex(i => i.TryGetValue("current", out var c) && c is true);
        return list;
    }

    /// <summary>A fila da extensão é da música que o Windows diz que está tocando?</summary>
    public bool Matches(NowPlaying t)
    {
        if (!Connected || List == null || t == null) return false;
        string a = (!string.IsNullOrEmpty(List.Now) ? List.Now : List.Current >= 0 ? List.Items[List.Current].Title : "").ToLowerInvariant();
        if (a.Length == 0) return true; // a fila não diz qual toca: confia na aba ativa
        string b = (t.Title ?? "").ToLowerInvariant();
        return a.Length > 0 && (b.Contains(a) || a.Contains(b));
    }

    public void Request() => _ = Send(sock, new Dictionary<string, object> { ["type"] = "get" });
    public void Command(string type) => _ = Send(sock, new Dictionary<string, object> { ["type"] = type }); // "shuffle" ou "repeat"
    public void Play(int index) => _ = Send(sock, new Dictionary<string, object> { ["type"] = "play", ["index"] = index });

    public void Stop() { try { sock?.Abort(); http?.Close(); } catch { } }
}
