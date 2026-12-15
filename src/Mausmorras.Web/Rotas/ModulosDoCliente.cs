using System.Text;
using System.Text.Json;

namespace Mausmorras.Web.Rotas;

static class ModulosDoCliente
{
    /// <summary>
    /// Dados e legenda por módulo: junta os arquivos de uma pasta numa resposta só (em ordem de nome), pra um módulo novo ser um arquivo novo
    /// e nunca uma linha em index.html. Cada .js roda isolado: um erro num módulo não derruba os outros.
    /// </summary>
    public static void MapModulosDoCliente(this WebApplication app)
    {
        app.MapGet("/dados-modulos.js", (IWebHostEnvironment env, HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Juntar(env, "js/dados", ".js", "text/javascript", true); });
        app.MapGet("/legenda.html", (IWebHostEnvironment env, HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Juntar(env, "legenda", ".html", "text/html", false); });
    }

    private static IResult Juntar(IWebHostEnvironment env, string pasta, string padrao, string tipo, bool isolar)
    {
        var arquivos = env.WebRootFileProvider.GetDirectoryContents(pasta).Where(f => !f.IsDirectory && f.Name.EndsWith(padrao, StringComparison.Ordinal))
            .OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
        var texto = new StringBuilder();
        foreach (var f in arquivos)
        {
            using var leitor = new StreamReader(f.CreateReadStream());
            var conteudo = leitor.ReadToEnd();
            if (isolar) texto.Append("try {\n").Append(conteudo).Append($"\n}} catch (e) {{ console.error({JsonSerializer.Serialize(f.Name)}, e); }}\n");
            else if (padrao == ".html") texto.Append("<div class=\"leg\" data-arq=\"").Append(f.Name[..^padrao.Length]).Append("\">").Append(conteudo).Append("</div>\n"); // a página separa a legenda em abas por este nome
            else texto.Append(conteudo).Append('\n');
        }
        return Results.Text(texto.ToString(), tipo + "; charset=utf-8");
    }
}
