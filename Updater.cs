using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GlowBar;

/// <summary>
/// Atualização automática pela última release do GitHub. Baixa o .zip, confere o SHA-256 que o GitHub publica,
/// troca o exe da pasta instalada (um exe em uso pode ser renomeado, só não apagado) e abre a versão nova.
/// A extensão do navegador vem dentro do exe e é atualizada na pasta do app quando a versão nova abre.
/// </summary>
static class Updater
{
    const string Repo = "luanwolf/GlowBar";
    const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";
    const string Downloads = "https://github.com/" + Repo + "/releases/download/";
    const long MaxZip = 50 << 20;
    public static string Old => Installer.Exe + ".old";
    public static string New => Installer.Exe + ".new";

    static Updater() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }

    public static Version Parse(string tag) => Version.TryParse((tag ?? "").TrimStart('v', 'V'), out var v) ? v : null;

    /// <summary>Deixa o GlowBar.exe novo pronto ao lado do atual. Devolve a versão, ou null se não há nada novo (ou deu erro).</summary>
    public static async Task<Version> Download()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GlowBar-Updater"); // a API do GitHub recusa pedido sem User-Agent
        http.DefaultRequestHeaders.ConnectionClose = true; // conexão nova a cada busca: uma guardada de horas atrás pode já ter sido fechada pelo GitHub
        var rel = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(await http.GetStringAsync(Api));
        var latest = Parse(rel.TryGetValue("tag_name", out var t) ? t as string : null);
        var mine = Assembly.GetExecutingAssembly().GetName().Version;
        if (latest == null || latest <= mine) return null;

        var asset = (rel.TryGetValue("assets", out var a) ? a as System.Collections.IEnumerable : null)?.OfType<Dictionary<string, object>>() // o JavaScriptSerializer devolve listas como ArrayList
            .FirstOrDefault(x => (x["name"] as string ?? "").EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
        string url = asset?["browser_download_url"] as string;
        if (url == null || !url.StartsWith(Downloads, StringComparison.Ordinal)) return null; // só baixa de release deste repositório

        var zip = await http.GetByteArrayAsync(url);
        if (zip.Length > MaxZip) return null;
        if (asset.TryGetValue("digest", out var d) && d is string digest && digest.StartsWith("sha256:"))
        {
            using var sha = SHA256.Create();
            string got = BitConverter.ToString(sha.ComputeHash(zip)).Replace("-", "");
            if (!string.Equals(got, digest.Substring(7), StringComparison.OrdinalIgnoreCase)) return null; // download corrompido ou trocado
        }

        using (var archive = new ZipArchive(new MemoryStream(zip)))
        {
            var exe = archive.Entries.FirstOrDefault(e => e.Name.Equals("GlowBar.exe", StringComparison.OrdinalIgnoreCase));
            if (exe == null) return null;
            File.Delete(New);
            exe.ExtractToFile(New);
        }
        // tem que ser um exe .NET do GlowBar, na versão anunciada
        var name = AssemblyName.GetAssemblyName(New);
        if (name.Name != "GlowBar" || name.Version < latest) { File.Delete(New); return null; }
        return latest;
    }

    /// <summary>Troca o exe atual pelo novo. Se der errado no meio, volta o antigo.</summary>
    public static bool Swap()
    {
        try
        {
            if (File.Exists(Old)) File.Delete(Old);
            File.Move(Installer.Exe, Old);
            try { File.Move(New, Installer.Exe); }
            catch { File.Move(Old, Installer.Exe); throw; }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Apaga o exe antigo que sobrou da última atualização. True se havia um (o app acabou de ser atualizado).</summary>
    public static bool CleanUp()
    {
        bool had = File.Exists(Old);
        try { if (had) File.Delete(Old); } catch { }
        try { if (File.Exists(New)) File.Delete(New); } catch { }
        return had;
    }
}
