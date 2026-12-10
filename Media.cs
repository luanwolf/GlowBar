using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using PlaybackStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace GlowBar;

/// <summary>O que está tocando agora. Só muda na thread da UI.</summary>
sealed class NowPlaying
{
    public string Title, Artist;
    public string Source; // app que toca (Spotify.exe, msedge.exe...)
    public Bitmap Art;
    public bool Playing, Shuffle, CanShuffle, CanRepeat;
    public int Repeat; // 0 desligado, 1 esta música, 2 a lista
    public TimeSpan Position, Duration;
    public DateTime PositionAt;

    public NowPlaying Copy() => (NowPlaying)MemberwiseClone();

    /// <summary>Posição estimada agora (o Windows só avisa a posição de tempos em tempos).</summary>
    public TimeSpan Now
    {
        get
        {
            var p = Playing ? Position + (DateTime.UtcNow - PositionAt) : Position;
            return Duration > TimeSpan.Zero && p > Duration ? Duration : p;
        }
    }
}

/// <summary>
/// Lê a música tocando pelo controle de mídia do Windows (o mesmo que aparece no volume e na tela de bloqueio).
/// Funciona com Spotify, navegadores, Groove, VLC e qualquer app que se registre nele.
/// </summary>
sealed class Media
{
    SessionManager mgr;
    Session session;
    public NowPlaying Current { get; private set; }
    public event Action Changed; // sempre chamado na thread da UI
    readonly Action<Action> ui;

    public Media(Action<Action> runOnUi) { ui = runOnUi; }

    public async void Start()
    {
        try
        {
            mgr = await SessionManager.RequestAsync();
            mgr.CurrentSessionChanged += (s, e) => ui(Attach);
            Attach();
        }
        catch { } // Windows sem o recurso: o player simplesmente não aparece
    }

    // tudo abaixo roda na thread da UI, então as leituras nunca se atropelam
    void Attach()
    {
        var next = mgr.GetCurrentSession();
        if (next == session) return;
        if (session != null)
        {
            session.MediaPropertiesChanged -= OnMedia;
            session.PlaybackInfoChanged -= OnChange;
            session.TimelinePropertiesChanged -= OnChange;
        }
        session = next;
        if (session != null)
        {
            session.MediaPropertiesChanged += OnMedia;
            session.PlaybackInfoChanged += OnChange;
            session.TimelinePropertiesChanged += OnChange;
        }
        Refresh();
    }

    void OnChange(Session s, object e) => ui(() => Refresh());
    void OnMedia(Session s, object e) => ui(() => Refresh(true)); // título ou capa mudaram

    int gen;              // só a leitura mais recente publica
    string artKey;        // música dona da capa abaixo
    Bitmap art;
    byte[] artBytes, prevBytes; // capa atual e a da música anterior, para comparar
    int artTries;
    bool busy, again;

    static string Key(NowPlaying t) => t.Title + "\n" + t.Artist;

    async void Refresh(bool media = false)
    {
        var s = session;
        int my = ++gen;
        NowPlaying t = null;
        GlobalSystemMediaTransportControlsSessionMediaProperties props = null;
        try
        {
            if (s != null)
            {
                props = await s.TryGetMediaPropertiesAsync();
                var info = s.GetPlaybackInfo();
                var tl = s.GetTimelineProperties();
                t = new NowPlaying
                {
                    Title = props.Title,
                    Source = s.SourceAppUserModelId,
                    Artist = string.IsNullOrEmpty(props.Artist) ? props.AlbumArtist : props.Artist,
                    Playing = info.PlaybackStatus == PlaybackStatus.Playing,
                    Shuffle = info.IsShuffleActive == true,
                    Repeat = (int)(info.AutoRepeatMode ?? Windows.Media.MediaPlaybackAutoRepeatMode.None),
                    CanShuffle = info.Controls.IsShuffleEnabled,
                    CanRepeat = info.Controls.IsRepeatEnabled,
                    Position = tl.Position,
                    Duration = tl.EndTime - tl.StartTime,
                    PositionAt = tl.LastUpdatedTime.UtcDateTime,
                };
                if (string.IsNullOrEmpty(t.Title)) t = null;
            }
        }
        catch { t = null; } // sessão fechou no meio da leitura
        if (my != gen || s != session) return;

        Bitmap old = null;
        if (t != null)
        {
            var key = Key(t);
            if (key != artKey)
            {
                old = art;
                artKey = key; prevBytes = artBytes ?? prevBytes; artBytes = null; art = null; artTries = 0; media = true;
            }
            t.Art = art;
        }
        Current = t;
        Changed?.Invoke();
        // tudo roda na thread da UI e quem desenha já trocou para a música nova: a capa velha pode ir embora
        old?.Dispose();
        if (t != null && (media || art == null)) LoadArt(props, artKey);
    }

    /// <summary>
    /// Baixa a capa separado do resto, para o título aparecer na hora. Quando a música troca, o navegador
    /// costuma mandar o título novo ainda com a capa velha, e a certa chega depois (às vezes sem avisar):
    /// capa igual à da música anterior ou ainda vazia faz tentar de novo em instantes.
    /// </summary>
    async void LoadArt(GlobalSystemMediaTransportControlsSessionMediaProperties props, string key)
    {
        if (busy) { again = true; return; } // uma leitura por vez; repete no fim
        busy = true;
        byte[] bytes = null;
        try
        {
            if (props?.Thumbnail != null)
            {
                using var ras = await props.Thumbnail.OpenReadAsync();
                using var src = ras.AsStreamForRead();
                var ms = new MemoryStream();
                await src.CopyToAsync(ms);
                bytes = ms.ToArray();
            }
        }
        catch { }
        busy = false;

        if (key == artKey)
        {
            // mesma capa da anterior pode ser o mesmo álbum: depois de umas tentativas, aceita
            bool stale = bytes != null && prevBytes != null && bytes.SequenceEqual(prevBytes) && artTries < 6;
            if (bytes == null || stale)
            {
                if (artTries++ < 15) { await Task.Delay(400); if (key == artKey && !again) Refresh(true); }
            }
            else if (artBytes == null || !bytes.SequenceEqual(artBytes))
            {
                try
                {
                    using var img = Image.FromStream(new MemoryStream(bytes));
                    var old = art;
                    art = new Bitmap(img); // cópia independente do stream
                    artBytes = bytes;
                    if (Current != null && Key(Current) == key) { Current.Art = art; Changed?.Invoke(); }
                    old?.Dispose(); // capa provisória trocada pela certa
                }
                catch { } // imagem corrompida: fica sem capa
            }
        }
        if (again) { again = false; Refresh(true); }
    }

    public async void ToggleShuffle() { try { if (session != null) await session.TryChangeShuffleActiveAsync(Current?.Shuffle != true); } catch { } }

    /// <summary>Desligado → repetir lista → repetir esta música → desligado, como no Spotify.</summary>
    public async void CycleRepeat()
    {
        var next = (Current?.Repeat ?? 0) switch { 0 => 2, 2 => 1, _ => 0 };
        try { if (session != null) await session.TryChangeAutoRepeatModeAsync((Windows.Media.MediaPlaybackAutoRepeatMode)next); } catch { }
    }
    public async void PlayPause() { try { if (session != null) await session.TryTogglePlayPauseAsync(); } catch { } }
    public async void Next() { try { if (session != null) await session.TrySkipNextAsync(); } catch { } }
    public async void Previous() { try { if (session != null) await session.TrySkipPreviousAsync(); } catch { } }
}
