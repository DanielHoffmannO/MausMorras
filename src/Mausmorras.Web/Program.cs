using Mausmorras.Web.Hospedagem;
using Mausmorras.Web.Rotas;

// O servidor web é só o hospedeiro do jogo (que vive em Mausmorras.Nucleo): liga o Relogio ao servidor,
// entrega o wwwroot e fala com o navegador por WebSocket.
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddJogo();
var app = builder.Build();

app.MapModulosDoCliente();   // /dados-modulos.js e /legenda.html
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseJogoWebSockets();
app.MapJogoWebSocket();          // /ws
app.Run();
