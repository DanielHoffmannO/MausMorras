using Mausmorras.Testes;

// "dotnet Mausmorras.Testes.dll [ciclos]" roda as provas (descobertas por [Prova]) e depois a simulação sem tela, imprimindo um resumo a cada 1000 ciclos.
// Ferramentas de save, por variável de ambiente: MM_CARREGAR_SAVE=arquivo.json.gz e MM_GERAR_REFERENCIA=pasta (ver docs/ARQUITETURA.md).
var ciclos = args.Select(a => int.TryParse(a, out var n) ? n : (int?)null).FirstOrDefault(n => n is not null) ?? 12000;
Teste.Rodar(ciclos);
