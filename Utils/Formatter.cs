using System;
using System.Globalization;

/// <summary>
/// Utilitário estático para formatação de dados do relatório
/// </summary>
public static class Formatter
{
    // Formata valor em Reais (R$)
    public static string FormatarPreco(double preco)
    {
        if (preco == 0)
            return "---";

        return preco.ToString("F2", CultureInfo.CurrentCulture);
    }

    // Formata variação percentual com sinal
    public static string FormatarVariacao(double variacao)
    {
        if (double.IsNaN(variacao) || variacao == 0)
            return "0,00%";

        string sinal = variacao >= 0 ? "+" : "";
        return $"{sinal}{variacao:F2}%";
    }

    // Formata data/hora brasileira
    public static string FormatarDataHora(DateTime dataHora)
    {
        return dataHora.ToString("dd/MM/yyyy HH:mm:ss");
    }

    // Formata data apenas
    public static string FormatarData(DateTime data)
    {
        return data.ToString("dd/MM/yyyy");
    }

    // Formata um número potencialmente nulo
    public static string FormatarValorNulo(double? valor)
    {
        if (!valor.HasValue || valor == 0)
            return "---";

        return valor.Value.ToString("F2", CultureInfo.CurrentCulture);
    }

    // Formata condição do clima
    public static string FormatarCondicaoClima(string codigoClima)
    {
        // Tabela simplificada de códigos do Open-Meteo
        switch (codigoClima)
        {
            case "0": case "1": return "Clareia";
            case "2": return "Nublado";
            case "3": return "Não disponível";
            case "45": case "48": return "Neblina";
            case "51": case "53": case "55": return "Chuva";
            case "56": case "57": return "Chuva Gelada";
            case "61": case "63": case "65": return "Chuva Contínua";
            case "66": case "67": return "Chuva Congelante";
            case "71": case "73": case "75": return "Neve";
            case "77": return "Grãos de Neve";
            case "80": case "81": case "82": return "Chuva de Inverno";
            case "95": case "96": case "99": return "Tempestade";
            default: return "Não disponível";
        }
    }

    // Formata probabilidade de chuva com %
    public static string FormatarProbabilidadeChuva(int probabilidade)
    {
        if (probabilidade <= 0)
            return "0%";

        return $"${probabilidade}%";
    }
}