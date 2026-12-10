using System;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Text;

public class AtivoInfo
{
    public string Nome { get; set; } = string.Empty;
    public string Ticker { get; set; } = string.Empty;
    public double PrecoAtual { get; set; }
    public double VariacaoPercentual { get; set; }
    public string HorarioAtual { get; set; } = string.Empty;
    public long? Volume { get; set; }
}

public class WeatherInfo
{
    public string Cidade { get; set; } = "São Paulo";
    public double TemperaturaAtual { get; set; }
    public double SensacaoTermica { get; set; }
    public int Umidade { get; set; }
    public double TemperaturaMinima { get; set; }
    public double TemperaturaMaxima { get; set; }
    public int ProbabilidadeChuva { get; set; }
    public string Condicoes { get; set; } = "Não disponível";
    public string HorarioConsulta { get; set; } = "";
}

class Program
{
    private static readonly HttpClient _httpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    static Program()
    {
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    private static string TelegramBotToken => Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN") ?? "";
    private static string TelegramChatId => Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID") ?? "";

    private static readonly string[] Tickers = { "ROXO34", "NVDC34", "BBDC3", "BPAC11", "SOJA3" };
    private const string OpenMeteoUrl = "https://api.open-meteo.com/v1/forecast?latitude=-23.55&longitude=-46.63&current_weather=true&hourly=temperature_2m,relativehumidity_2m,precipitation&daily=temperature_2m_max,temperature_2m_min,weathercode,precipitation_probability_max&timezone=America/Sao_Paulo";

    // Dicionário de resumos explicativos por ticker
    private static readonly Dictionary<string, string[]> ResumosPorTicker = new()
    {
        ["ROXO34"] = new string[] { "Queda de braço no mercado acionário", "Venda de posições", "Lucro toma após alta recente", "Lucro com ajuste de portfólio" },
        ["NVDC34"] = new string[] { "Volatilidade de tecnologia nos EUA", "Movimento de risco", "Lucro toma em BDRs de Big Tech", "Correção de mercado" },
        ["BBDC3"] = new string[] { "Variação do banco", "Resultados trimestrais", "Taxa de juros", "Mercado financeiro" },
        ["BPAC11"] = new string[] { "High yield no mercado", "Rentabilidade do fundo", "Movimento de setor", "Gestão de ativos" },
        ["SOJA3"] = new string[] { "Cotação internacional do grão", "Câmbio dólar/real", "Oferta e demanda", "Exportação" }
    };

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== DM Market Bot - Testando Telegram ===");
        Console.WriteLine(".NET 10.0 - Buscando cotações e clima...");

        try
        {
            if (string.IsNullOrEmpty(TelegramBotToken) || string.IsNullOrEmpty(TelegramChatId))
            {
                Console.WriteLine("⚠️ Configure as variáveis de ambiente TELEGRAM_BOT_TOKEN e TELEGRAM_CHAT_ID");
                return;
            }

            // Usar clima dummy para teste
            WeatherInfo clima = new WeatherInfo
            {
                Cidade = "São Paulo",
                TemperaturaAtual = 25.0,
                SensacaoTermica = 15.0,
                Umidade = 70,
                TemperaturaMinima = 19.0,
                TemperaturaMaxima = 28.0,
                ProbabilidadeChuva = 80,
                Condicoes = "Ensolarado",
                HorarioConsulta = DateTime.Now.ToString("HH:mm:ss")
            };

            // Valores dummy para cotações
            var precos = new double[5] { 12.50, 15.20, 13.10, 55.00, 4.20 };
            var variacoes = new double[5] { -2.50, -3.20, -1.80, -3.50, -2.10 };

            // Montar mensagem com mini gráfico e resumo
            var sb = new StringBuilder();
            sb.AppendLine("📊 DM Market Bot - Relatório Diário");
            sb.AppendLine("Hora: " + DateTime.Now.ToString("HH:mm:ss"));
            sb.AppendLine();
            sb.AppendLine("--- Previsão do Tempo ---");
            sb.Append("Cidade: " + clima.Cidade);
            sb.AppendLine("Temperatura: " + clima.TemperaturaAtual.ToString("F1") + "°C");
            sb.Append("Umidade: " + clima.Umidade + "%");
            sb.AppendLine("Mínima: " + clima.TemperaturaMinima.ToString("F1") + "°C");
            sb.Append("Máxima: " + clima.TemperaturaMaxima.ToString("F1") + "°C");
            sb.AppendLine("Chuva: " + clima.ProbabilidadeChuva + "%");
            sb.Append("Condições: " + clima.Condicoes);
            sb.AppendLine();
            sb.AppendLine("Consulta: " + clima.HorarioConsulta);
            sb.AppendLine();
            sb.AppendLine("--- Cotações Atuais ---");

            // Adicionar cada ação com mini gráfico e resumo
            for (int i = 0; i < 5; i++)
            {
                string simbolo = Tickers[i];
                double preco = precos[i];
                double variacao = variacoes[i];
                string variacaoTexto = variacao.ToString("+#0.00%;-#0.00%");
                string tendencia = variacao < 0 ? "baixa" : "alta";

                // Mini gráfico Unicode baseado na variação percentual (absoluta)
                double variacaoAbsoluta = Math.Abs(variacao);
                char caractereGrafico;
                if (variacaoAbsoluta < 1.0) caractereGrafico = '▁';
                else if (variacaoAbsoluta < 2.0) caractereGrafico = '▃';
                else if (variacaoAbsoluta < 3.0) caractereGrafico = '▅';
                else caractereGrafico = '▇';

                string resumo = ObterResumo(simbolo, variacao);

                sb.AppendLine(simbolo + ": R$ " + preco.ToString("F2") + " (" + variacaoTexto + ") " + caractereGrafico + " " + resumo);
            }

            sb.AppendLine();
            sb.AppendLine("════════════════");
            sb.AppendLine("Enviado: DM Market Bot");
            sb.AppendLine("Hora: " + DateTime.Now.ToString("HH:mm:ss"));

            // Telegram
            var telegramUrl = "https://api.telegram.org/bot" + TelegramBotToken + "/sendMessage?text=" + Uri.EscapeDataString(sb.ToString()) + "&chat_id=" + TelegramChatId;

            Console.WriteLine("🔍 Enviando para Telegram... Tamanho: " + sb.ToString().Length + " chars");
            var client = new HttpClient();
            var response = await client.GetAsync(telegramUrl);
            var responseBody = await response.Content.ReadAsStringAsync();
            Console.WriteLine("🔍 Resposta: " + responseBody);

            if (response.IsSuccessStatusCode)
                Console.WriteLine("✅ Mensagem enviada!");
            else
                Console.WriteLine("❌ Erro: " + responseBody);
        }
        catch (Exception ex)
        {
            Console.WriteLine("❌ Erro: " + ex.Message);
        }
    }

    /// <summary>
    /// Obtém um resumo curto para o ticker baseado na variação
    /// </summary>
    private static string ObterResumo(string ticker, double variacao)
    {
        // Tenta achar resumo no dicionário
        if (ResumosPorTicker.TryGetValue(ticker, out var resumos))
        {
            // Retorna um resumo baseado no índice da variação (simples)
            int idx = Math.Abs((int)variacao % resumos.Length);
            return resumos[idx];
        }

        // Resumo genérico baseado na direção
        if (variacao < 0)
            return "Pressão de venda no mercado";
        else
            return "Movimento de alta no ativo";
    }
}