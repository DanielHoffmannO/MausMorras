using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Testes;

/// <summary>
/// Marca uma prova: método estático de <see cref="Teste"/> sem parâmetros ou com um <see cref="Mundo"/> (o mundo compartilhado).
/// As provas rodam em ordem crescente de <paramref name="ordem"/> (empate: pelo nome). Acrescentar uma prova = um arquivo novo
/// Mausmorras.Testes/<pasta>/Teste.Assunto.cs; nenhum arquivo compartilhado muda. Faixas de ordem: ver docs/ARQUITETURA.md.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
sealed class ProvaAttribute(int ordem, string nome) : Attribute
{
    public int Ordem { get; } = ordem;
    public string Nome { get; } = nome;
}
