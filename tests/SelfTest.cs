using System;
using System.Drawing;
using System.Linq;

namespace GlowBar;

/// <summary>Confere as partes sem tela do app. Sai com 1 se algo falhou.</summary>
static class SelfTest
{
    static int fails;

    static void Check(bool ok, string what)
    {
        if (ok) return;
        fails++;
        Console.WriteLine("FALHOU: " + what);
    }

    static string Join(System.Collections.Generic.List<(string t, bool emoji)> runs) => string.Concat(runs.Select(r => r.t));

    static int Main()
    {
        // texto com emoji: cada pedaço vai para a sua fonte
        Check(Draw.Runs("Sem emoji nenhum") == null, "texto sem emoji segue o caminho de sempre");
        Check(Draw.Runs("") == null && Draw.Runs(null) == null, "texto vazio");
        var r = Draw.Runs("\U0001F534 ZERANDO");
        Check(r.Count == 2 && r[0] == ("\U0001F534", true) && r[1] == (" ZERANDO", false), "emoji no começo");
        var m = Draw.Runs("Lo-fi \U0001F3B5 para estudar");
        Check(m.Count == 3 && m[1].emoji && !m[0].emoji && !m[2].emoji, "emoji no meio");
        Check(Join(Draw.Runs("ok \U0001F44D\U0001F3FD ❤️")) == "ok \U0001F44D ❤", "tom de pele e seletor de emoji somem");
        Check(Join(Draw.Runs("\U0001F468‍\U0001F469")) == "\U0001F468\U0001F469", "junta-emoji some");
        Check(Draw.Runs("️") is { Count: 0 }, "só caractere invisível");

        using (var b = new Bitmap(200, 40))
        using (var g = Graphics.FromImage(b))
        {
            var f = new Font("Segoe UI", 10);
            Check(Draw.Measure(g, "\U0001F534 x", f) > Draw.Measure(g, " x", f), "emoji conta na largura");
            Check(Math.Abs(Draw.Measure(g, "abc", f) - g.MeasureString("abc", f).Width) < 0.01, "sem emoji mede como antes");
            // não cabe: corta com "…" sem erro, até quando nem o emoji cabe
            Draw.Text(g, "\U0001F525 título comprido demais para caber aqui \U0001F680", f, Color.White, new RectangleF(0, 0, 60, 20));
            Draw.Text(g, "\U0001F525", f, Color.White, new RectangleF(0, 0, 2, 20), StringAlignment.Far);
        }

        // tag da release que o atualizador compara com a versão do exe
        Check(Updater.Parse("v2.3.0") == new Version(2, 3, 0), "tag da release");
        Check(Updater.Parse("lixo") == null && Updater.Parse(null) == null, "tag inválida");

        // modo avião: lê o registro sem erro (o valor depende da máquina)
        using (var a = new AirplaneWatch(_ => { })) _ = a.On;

        Console.WriteLine(fails == 0 ? "Autoteste ok" : fails + " falha(s)");
        return fails == 0 ? 0 : 1;
    }
}
