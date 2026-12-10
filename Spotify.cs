using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace GlowBar;

/// <summary>Lista de músicas mostrada no player: playlist, álbum ou fila, de qualquer serviço.</summary>
sealed class TrackList
{
    public string Service, Name, Note; // Note: aviso em vez da lista ("precisa do Premium", erro...)
    public List<Song> Items = new();
    public int Current = -1;
    public string Context;             // Spotify: o que está tocando (playlist, álbum); nulo = fila
    public string Now;                 // extensão: título tocando na aba
    public bool? Shuffle;              // extensão: aleatório ligado; nulo = o site só embaralha uma vez
    public int Repeat;                 // extensão: 0 desligado, 1 esta música, 2 a lista
}

sealed class Song { public string Title, Artist, Uri; }

/// <summary>
/// Spotify pela Web API, com o app de desenvolvedor do próprio usuário (Client ID) e login PKCE:
/// o GlowBar nunca vê a senha, só guarda o token de renovação, criptografado para o usuário do Windows.
/// </summary>
sealed class Spotify
{
    public const string Redirect = "http://127.0.0.1:8888/"; // o mesmo do Soranix: dá para usar o mesmo app do painel
    const string KeyPath = @"Software\GlowBar";
    const string Scopes = "user-read-playback-state user-modify-playback-state user-read-currently-playing playlist-read-private playlist-read-collaborative user-library-read";
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static readonly JavaScriptSerializer json = new() { MaxJsonLength = int.MaxValue };

    string access;
    DateTime accessUntil;
    public string ClientId => Read("SpotifyClientId");
    // "Spotify" era o nome guardado pela versão anterior quando a conta não abria: não é um nome de verdade
    public string User => Read("SpotifyUser") is string u && u != "Spotify" ? u : null;
    public bool Connected => !string.IsNullOrEmpty(Refresh);

    static Spotify() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }

    static string Read(string name) => Registry.GetValue(@"HKEY_CURRENT_USER\" + KeyPath, name, null) as string;
    static void Write(string name, string value)
    {
        using var k = Registry.CurrentUser.CreateSubKey(KeyPath);
        if (value == null) k.DeleteValue(name, false); else k.SetValue(name, value);
    }

    /// <summary>Token de renovação, protegido com DPAPI (só este usuário do Windows abre).</summary>
    static string Refresh
    {
        get
        {
            try { return Read("SpotifyToken") is string s ? Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)) : null; }
            catch { return null; }
        }
        set => Write("SpotifyToken", value == null ? null : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser)));
    }

    public void Disconnect() { Refresh = null; Write("SpotifyUser", null); access = null; }

    static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Abre a página de login do Spotify no navegador e espera a volta em 127.0.0.1:8888. Devolve o erro, ou null.</summary>
    public async Task<string> Connect(string clientId)
    {
        clientId = clientId?.Trim();
        if (string.IsNullOrEmpty(clientId)) return "Cole o Client ID do seu app do Spotify";
        var rnd = new byte[48];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rnd);
        string verifier = B64Url(rnd), state = B64Url(rnd.Take(12).ToArray());
        string challenge;
        using (var sha = SHA256.Create()) challenge = B64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));

        var listener = new HttpListener();
        listener.Prefixes.Add(Redirect);
        try { listener.Start(); }
        catch { return "A porta 8888 está em uso (o Soranix está aberto?). Feche e tente de novo"; }
        try
        {
            Process.Start("https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(clientId)
                + "&scope=" + Uri.EscapeDataString(Scopes) + "&redirect_uri=" + Uri.EscapeDataString(Redirect)
                + "&code_challenge_method=S256&code_challenge=" + challenge + "&state=" + state);

            var wait = listener.GetContextAsync();
            if (await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(3))) != wait) return "O login não voltou a tempo. Tente de novo";
            var ctx = wait.Result;
            var q = ctx.Request.QueryString;
            bool ok = q["state"] == state && !string.IsNullOrEmpty(q["code"]);
            var page = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><body style=\"font:16px 'Segoe UI';background:#1A242B;color:#fff;display:grid;place-items:center;height:90vh\">"
                + (ok ? "Pronto! Pode fechar esta aba e voltar para o GlowBar." : "O login não deu certo. Volte para o GlowBar e tente de novo.") + "</body>");
            ctx.Response.ContentType = "text/html; charset=utf-8";
            await ctx.Response.OutputStream.WriteAsync(page, 0, page.Length);
            ctx.Response.Close();
            if (!ok) return q["error"] == "access_denied" ? "Você cancelou o login" : "O Spotify não confirmou o login";

            var tok = await Post(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["code"] = q["code"], ["redirect_uri"] = Redirect,
                ["client_id"] = clientId, ["code_verifier"] = verifier,
            });
            if (tok == null) return "O Spotify recusou o Client ID. Confira o Client ID e o endereço de retorno no painel";
            Write("SpotifyClientId", clientId);
            Save(tok);
            var (st, me) = await Api("GET", "me");
            Write("SpotifyUser", Str(me, "display_name") ?? Str(me, "id"));
            return st < 300 ? null : "Conectou, mas " + Explain(st);
        }
        catch (Exception e) { return "Falhou: " + e.Message; }
        finally { listener.Close(); }
    }

    async Task<Dictionary<string, object>> Post(Dictionary<string, string> form)
    {
        var r = await http.PostAsync("https://accounts.spotify.com/api/token", new FormUrlEncodedContent(form));
        return r.IsSuccessStatusCode ? json.Deserialize<Dictionary<string, object>>(await r.Content.ReadAsStringAsync()) : null;
    }

    void Save(Dictionary<string, object> tok)
    {
        access = Str(tok, "access_token");
        accessUntil = DateTime.UtcNow.AddSeconds(Convert.ToInt32(tok["expires_in"]) - 60);
        if (Str(tok, "refresh_token") is string r) Refresh = r; // o Spotify pode trocar o token de renovação
    }

    async Task<string> Token()
    {
        if (access != null && DateTime.UtcNow < accessUntil) return access;
        if (Refresh is not string r) return null;
        var tok = await Post(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = r, ["client_id"] = ClientId });
        if (tok == null) { Disconnect(); return null; } // acesso revogado no Spotify: pede login de novo
        Save(tok);
        return access;
    }

    /// <summary>Chamada à Web API. Devolve o status HTTP e o JSON (ou null).</summary>
    async Task<(int, Dictionary<string, object>)> Api(string method, string path, object body = null)
    {
        var token = await Token();
        if (token == null) return (401, null);
        var req = new HttpRequestMessage(new HttpMethod(method), "https://api.spotify.com/v1/" + path);
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        if (body != null) req.Content = new StringContent(json.Serialize(body), Encoding.UTF8, "application/json");
        else if (method != "GET") req.Content = new StringContent("");
        var r = await http.SendAsync(req);
        var text = await r.Content.ReadAsStringAsync();
        Dictionary<string, object> data = null;
        if (text.StartsWith("{")) try { data = json.Deserialize<Dictionary<string, object>>(text); } catch { }
        if ((int)r.StatusCode >= 400) lastError = Str(Obj(data, "error"), "message") ?? (text.Length > 120 ? text.Substring(0, 120) : text);
        return ((int)r.StatusCode, data);
    }

    string lastError; // mensagem do Spotify no último erro

    /// <summary>Erro da API em português, com a mensagem original do Spotify para dar para pesquisar.</summary>
    string Explain(int st)
    {
        string msg = string.IsNullOrWhiteSpace(lastError) ? "" : $" (Spotify: \"{lastError.Trim()}\")";
        if (st == 401) return "o login expirou. Conecte o Spotify de novo nas configurações";
        if (st == 429) return "o Spotify pediu um tempo. Tente daqui a pouco";
        if (st == 403 && (lastError ?? "").IndexOf("premium", StringComparison.OrdinalIgnoreCase) >= 0)
            return "o Spotify só libera a API de apps de desenvolvedor para contas Premium" + msg;
        if (st == 403) return "o Spotify recusou. No painel do app, em User Management, adicione o e-mail da sua conta do Spotify" + msg;
        return $"o Spotify respondeu com erro {st}" + msg;
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);

    static string Str(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v as string : null;
    static Dictionary<string, object> Obj(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
    static IEnumerable<Dictionary<string, object>> Arr(Dictionary<string, object> d, string k) =>
        d != null && d.TryGetValue(k, out var v) && v is IEnumerable e ? e.OfType<Dictionary<string, object>>() : Enumerable.Empty<Dictionary<string, object>>();

    static Song ToSong(Dictionary<string, object> t) => t == null ? null : new Song
    {
        Title = Str(t, "name"), Uri = Str(t, "uri"),
        Artist = string.Join(", ", Arr(t, "artists").Select(a => Str(a, "name"))),
    };

    /// <summary>O que está tocando: a playlist, o álbum ou as curtidas inteiras; senão, a fila.</summary>
    public async Task<TrackList> Load()
    {
        var list = new TrackList { Service = "Spotify" };
        try
        {
            var (st, player) = await Api("GET", "me/player");
            if (st >= 400) { list.Note = Cap(Explain(st)); return list; }
            if (player == null) { list.Note = "Nada tocando no Spotify agora"; return list; } // 204: nenhum aparelho tocando
            string now = Str(Obj(player, "item"), "uri");
            var ctx = Obj(player, "context");
            string type = Str(ctx, "type"), uri = Str(ctx, "uri");
            string id = uri?.Split(':').Last();

            if (type == "playlist")
            {
                var (s1, pl) = await Api("GET", $"playlists/{id}?fields=name");
                // a API nova chama as faixas de "items"; a antiga, de "tracks"
                var (s2, items) = await Api("GET", $"playlists/{id}/items?limit=100");
                if (s2 >= 400) (s2, items) = await Api("GET", $"playlists/{id}/tracks?limit=100");
                if (s1 == 200 && s2 == 200) { list.Name = Str(pl, "name"); list.Items = Arr(items, "items").Select(i => ToSong(Obj(i, "track") ?? Obj(i, "item"))).Where(t => t?.Uri != null).ToList(); list.Context = uri; }
                else list.Note = "A playlist não abriu: " + Explain(s2 >= 400 ? s2 : s1);
            }
            else if (type == "album")
            {
                var (s1, al) = await Api("GET", $"albums/{id}");
                if (s1 == 200) { list.Name = Str(al, "name"); list.Items = Arr(Obj(al, "tracks"), "items").Select(ToSong).ToList(); list.Context = uri; }
            }
            else if (type == "collection")
            {
                var (s1, liked) = await Api("GET", "me/tracks?limit=50");
                if (s1 == 200) { list.Name = "Músicas Curtidas"; list.Items = Arr(liked, "items").Select(i => ToSong(Obj(i, "track"))).ToList(); list.Context = uri; }
            }

            if (list.Context == null) // tocando de outro lugar, ou playlist do próprio Spotify (Daily Mix etc.), que a API não abre
            {
                var (s1, q) = await Api("GET", "me/player/queue");
                if (s1 == 200)
                {
                    list.Name = "Fila";
                    list.Note = null; // a playlist não abriu, mas a fila serve
                    list.Items = new[] { ToSong(Obj(q, "currently_playing")) }.Concat(Arr(q, "queue").Select(ToSong)).Where(t => t?.Uri != null).ToList();
                }
                else list.Note ??= Cap(Explain(s1));
            }
            list.Current = list.Items.FindIndex(t => t.Uri == now);
        }
        catch (Exception e) { list.Note = "Sem resposta do Spotify: " + e.Message; }
        return list;
    }

    /// <summary>Toca a música escolhida. Devolve o aviso para mostrar, ou null se deu certo.</summary>
    public async Task<string> Play(TrackList list, int i)
    {
        try
        {
            int st;
            if (list.Context != null)
                (st, _) = await Api("PUT", "me/player/play", new Dictionary<string, object> { ["context_uri"] = list.Context, ["offset"] = new Dictionary<string, object> { ["uri"] = list.Items[i].Uri } });
            else
            {
                // a fila não deixa pular direto para um item: avança uma por uma
                st = 204;
                for (int n = Math.Max(0, list.Current); n < i && st < 300; n++) (st, _) = await Api("POST", "me/player/next");
            }
            return st switch
            {
                < 300 => null,
                404 => "Abra o Spotify em algum aparelho primeiro",
                _ => Cap(Explain(st)),
            };
        }
        catch (Exception e) { return "Sem resposta do Spotify: " + e.Message; }
    }
}
