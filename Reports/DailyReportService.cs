using System;
using System.Text;

/// <summary>
/// Serviço responsável por gerar relatórios simplificados de cotações
/// </summary>
public static class DailyReportService
{
    // Nomes fixos dos ativos (ordem correspondente aos tickers)
    private static readonly string[] NomesAtivos = {
        "Nubank (ROXO34)",
        "NVIDIA BDR (NVDC34)",
        "Bradesco (BBDC3)",
        "BTG Pactual (BPAC11)",
        "Soja (SOJA3)"
    };

    /// <summary>
    /// Gera resumo simplificado das cotações
    /// </summary>
    public static string GerarResumoCotacoes(AtivoInfo?[] ativos)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("╔══ DM MARKET BOT ══");
            sb.AppendLine($"⏰ {DateTime.Now:HH:mm:ss}");
            sb.AppendLine();

            sb.AppendLine("--- Cotações ---");
            if (ativos != null)
            {
                for (int i = 0; i < ativos.Length; i++)
                {
                    // Usa nome fixo da matriz, ou do ativo se disponível
                    string nome = i < NomesAtivos.Length ? NomesAtivos[i] : "Ativo desconhecido";
                    if (ativos[i] != null)
                    {
                        sb.AppendLine($"{nome,-20} | " +
                                      $"R$ {ativos[i].PrecoAtual,8:F2} | " +
                                      $"{ativos[i].VariacaoPercentual,6:F2}%");
                    }
                    else
                    {
                        sb.AppendLine($"{nome,-20} | Indisponível");
                    }
                }
            }
            else
            {
                sb.AppendLine("⚪ Nenhum dado disponível");
            }

            sb.AppendLine("╚══════════════════════");
            return sb.ToString();
        }
        catch (Exception ex)
        {
            return $"❌ Erro ao gerar resumo: {ex.Message}";
        }
    }

    /// <summary>
    /// Gera relatório simples de uma linha por ativo
    /// </summary>
    public static string LinhaUnicaPorAtivo(AtivoInfo?[] ativos)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("╔══ DM MARKET BOT ══");
            sb.AppendLine($"⏰ {DateTime.Now:HH:mm:ss}");
            sb.AppendLine();

            sb.AppendLine("--- Cotações ---");
            if (ativos != null)
            {
                for (int i = 0; i < ativos.Length; i++)
                {
                    if (ativos[i] != null)
                    {
                        sb.AppendLine($"{NomesAtivos[i],-20} | " +
                                      $"R$ {ativos[i].PrecoAtual,8:F2} | " +
                                      $"{ativos[i].VariacaoPercentual,6:F2}%");
                    }
                }
            }
            sb.AppendLine("╚══════════════════════");
            return sb.ToString();
        }
        catch (Exception ex)
        {
            return $"❌ Erro: {ex.Message}";
        }
    }
}