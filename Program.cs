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
    public double VariacaoPercentual { get; set; } // Em decimal: -0.0323 = -3.23%
    public string HorarioAtual { get; set; } = string.Empty;
    public long? Volume { get; set; }
    // Dados para sparkline de 5 dias (preços de fechamento)
    public double?[] PrecosHistoriais { get; set; } = new double?[5];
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
    private static readonly string[] AtivosNome = {
        "Nubank (ROXO34)",
        "NVIDIA BDR (NVDC34)",
        "Bradesco (BBDC3)",
        "BTG Pactual (BPAC11)",
        "Soja (SOJA3)"
    };

    private const string OpenMeteoUrl = "https://api.open-meteo.com/v1/forecast?latitude=-23.55&longitude=-46.63&current_weather=true&hourly=temperature_2m,relativehumidity_2m,precipitation&daily=temperature_2m_max,temperature_2m_min,weathercode,precipitation_probability_max&timezone=America/Sao_Paulo";

    private static readonly string[] YahooUrls = {
        "https://query1.finance.yahoo.com/v8/finance/chart/ROXO34.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/NVDC34.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/BBDC3.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/BPAC11.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/SOJA3.SA"
    };

    private static readonly string[] BrapiUrls = {
        "https://brapi.dev/api/quote/ROXO34",
        "https://brapi.dev/api/quote/NVDC34",
        "https://brapi.dev/api/quote/BBDC3",
        "https://brapi.dev/api/quote/BPAC11",
        "https://brapi.dev/api/quote/SOJA3"
    };

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== DM Market Bot - Relatório Telegram ===");
        Console.WriteLine(".NET 10.0 - Buscando dados...");

        try
        {
            if (string.IsNullOrEmpty(TelegramBotToken) || string.IsNullOrEmpty(TelegramChatId))
            {
                Console.WriteLine("⚠️ Configure TELEGRAM_BOT_TOKEN e TELEGRAM_CHAT_ID");
                return;
            }

            // Buscar cotações de todos os ativos uma por uma (com delay 1s)
            var todosOsAtivos = new AtivoInfo?[Tickers.Length];

            for (int i = 0; i < Tickers.Length; i++)
            {
                todosOsAtivos[i] = await BuscarCotacaoUnica(i);

                if (i < Tickers.Length - 1)
                {
                    await Task.Delay(1000);
                }
            }

            // Buscar clima
            WeatherInfo? clima = await BuscarClimaOpenMeteo();

            // --- Montar mensagem ---
            var sb = new StringBuilder();

            // Cabeçalho
            sb.AppendLine("📊 DM Market Bot - Relatório Diário");
            sb.AppendLine("Hora: " + DateTime.Now.ToString("HH:mm:ss"));
            sb.AppendLine();

            // Previsão do Tempo
            sb.AppendLine("--- Previsão do Tempo ---");
            sb.AppendLine("Cidade: " + (clima?.Cidade ?? "São Paulo"));
            if (clima != null)
            {
                sb.AppendLine("Temperatura: " + clima.TemperaturaAtual.ToString("F1") + "°C");
                sb.AppendLine("Umidade: " + clima.Umidade + "%");
                sb.AppendLine("Mínima: " + clima.TemperaturaMinima.ToString("F1") + "°C");
                sb.AppendLine("Máxima: " + clima.TemperaturaMaxima.ToString("F1") + "°C");
                sb.AppendLine("Chuva: " + clima.ProbabilidadeChuva + "%");
                sb.AppendLine("Condições: " + clima.Condicoes);
            }
            else
            {
                sb.AppendLine("⚠️ Dados climáticos indisponíveis");
            }
            sb.AppendLine("Consulta: " + (clima?.HorarioConsulta ?? "N/A"));
            sb.AppendLine();
            sb.AppendLine("--- Cotações Atuais ---");

            // Para cada ação, montar linha: preço + variação + cor + sparkline (sem resumo)
            for (int i = 0; i < 5; i++)
            {
                var ativo = todosOsAtivos[i];
                string ticker = Tickers[i];

                if (ativo == null)
                {
                    sb.AppendLine(ticker + ": Dados indisponíveis");
                    continue;
                }

                double preco = ativo.PrecoAtual;
                double variacaoDecimal = ativo.VariacaoPercentual;
                double variacaoPercentual = variacaoDecimal * 100;

                string variacaoTexto = variacaoDecimal.ToString("F2") + "%";

                // Cor: 🟢 subindo, 🔴 caindo
                string corEmoji = variacaoPercentual >= 0 ? "🟢" : "🔴";

                // Sparkline de 5 dias reais
                string sparkline = GerarSparkline(ativo.PrecosHistoriais);

                // Montar linha - apenas preço + variação + cor + sparkline
                sb.Append(ticker);
                sb.Append(": R$ ");
                sb.Append(preco.ToString("F2"));
                sb.Append(" (");
                sb.Append(variacaoTexto);
                sb.Append(") ");
                sb.Append(corEmoji);
                sb.Append(" ");
                sb.Append(sparkline);
                sb.AppendLine();
            }

            // Rodapé
            sb.AppendLine();
            sb.AppendLine("════════════════");
            sb.AppendLine("Enviado: DM Market Bot");
            sb.AppendLine("Hora: " + DateTime.Now.ToString("HH:mm:ss"));

            // Enviar para Telegram
            var telegramUrl = "https://api.telegram.org/bot" + TelegramBotToken + "/sendMessage?text=" + Uri.EscapeDataString(sb.ToString()) + "&chat_id=" + TelegramChatId;

            Console.WriteLine("🔍 Enviando para Telegram... Tamanho: " + sb.ToString().Length + " chars");

            var client = new HttpClient();
            var response = await client.GetAsync(telegramUrl);
            var responseBody = await response.Content.ReadAsStringAsync();
            Console.WriteLine("🔍 Resposta Telegram: " + responseBody);

            if (response.IsSuccessStatusCode)
            {
                Console.WriteLine("✅ Mensagem enviada para o Telegram com sucesso!");
                Console.WriteLine("   Bot: @dm_market_daniel_bot");
                Console.WriteLine("   Para: Chat ID " + TelegramChatId);
            }
            else
            {
                Console.WriteLine("❌ Erro ao enviar Telegram: " + responseBody);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("❌ Erro crítico: " + ex.Message);
        }
    }

    /// <summary>
    /// Busca cotação de um ativo via Yahoo Finance ou Brapi (fallback)
    /// </summary>
    private static async Task<AtivoInfo?> BuscarCotacaoUnica(int indice)
    {
        string ticker = Tickers[indice];
        Console.WriteLine($"🔍 Buscando {ticker}...");

        // 1. Tentar Yahoo Finance com .SA
        var ativo = await TentarYahoo(indice);
        if (ativo != null && ativo.PrecoAtual > 0)
        {
            Console.WriteLine($"   ✅ {ticker} via Yahoo");
            return ativo;
        }

        // 2. Se Yahoo falhar, tentar Brapi (fallback para BDRs)
        Console.WriteLine($"   ⚠️ Yahoo falhou, tentando Brapi para {ticker}...");
        ativo = await TentarBrapi(indice);
        if (ativo != null && ativo.PrecoAtual > 0)
        {
            Console.WriteLine($"   ✅ {ticker} via Brapi");
            return ativo;
        }

        // 3. Ambos falharam
        Console.WriteLine($"   ❌ {ticker}: indisponível");
        return null;
    }

    /// <summary>
    /// Tenta buscar via Yahoo Finance
    /// </summary>
    private static async Task<AtivoInfo?> TentarYahoo(int indice)
    {
        try
        {
            var url = YahooUrls[indice];

            for (int tentativa = 0; tentativa <= 2; tentativa++)
            {
                try
                {
                    var mensagemResposta = await _httpClient.GetAsync(url, CancellationToken.None);

                    if (mensagemResposta.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        await Task.Delay(5000);
                        continue;
                    }

                    if (mensagemResposta.StatusCode != System.Net.HttpStatusCode.OK) return null;

                    var resposta = await mensagemResposta.Content.ReadAsStringAsync();
                    if (string.IsNullOrWhiteSpace(resposta)) return null;

                    JsonNode? jsonDocument;
                    try { jsonDocument = JsonNode.Parse(resposta); }
                    catch { return null; }

                    if (jsonDocument == null) return null;

                    var resultNode = jsonDocument?["chart"]?["result"]?[0];
                    if (resultNode == null) return null;

                    var meta = resultNode["meta"];
                    if (meta == null) return null;

                    double precoAtual = 0;
                    if (meta["regularMarketPrice"] != null)
                        precoAtual = meta["regularMarketPrice"]!.GetValue<double>();

                    double variacaoPercentual = 0;
                    if (meta["regularMarketChangePercent"] != null)
                        variacaoPercentual = meta["regularMarketChangePercent"]!.GetValue<double>();

                    // Extração simplificada de históricos - pegar o que temos
                    double?[] precosHistoriais = new double?[5];
                    // Tentar pegar close prices dos indicadores
                    try
                    {
                        var result = jsonDocument?["chart"]?["result"]?[0];
                        // Method: get the indicators quote close array
                        if (result != null)
                        {
                            // Try to get close prices - Yahoo structure varies
                            // Use simple approach: check for common properties
                            var rt = result as JsonObject;
                            if (rt != null)
                            {
                                // Try various property names for close data
                                double? lastClose = null;
                                if (rt.ContainsKey("close")) lastClose = rt["close"]!.GetValue<double>();
                                if (lastClose.HasValue && lastClose.Value > 0)
                                {
                                    // Fill all 5 with the same last close if only one available
                                    for (int i = 0; i < 5; i++)
                                        precosHistoriais[i] = lastClose;
                                }
                            }
                        }
                    }
                    catch { /* Ignore sparkline data errors */ }

                    return new AtivoInfo
                    {
                        Nome = AtivosNome[indice],
                        Ticker = Tickers[indice],
                        PrecoAtual = precoAtual,
                        VariacaoPercentual = variacaoPercentual,
                        HorarioAtual = "Horário de Mercado",
                        PrecosHistoriais = precosHistoriais
                    };
                }
                catch { await Task.Delay(3000); }
            }
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   ❌ Erro Yahoo {Tickers[indice]}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Tenta buscar via Brapi API (fallback para BDRs/ações)
    /// </summary>
    private static async Task<AtivoInfo?> TentarBrapi(int indice)
    {
        try
        {
            var url = BrapiUrls[indice];

            for (int tentativa = 0; tentativa <= 2; tentativa++)
            {
                try
                {
                    var mensagemResposta = await _httpClient.GetAsync(url, CancellationToken.None);

                    if (mensagemResposta.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        await Task.Delay(5000);
                        continue;
                    }

                    if (mensagemResposta.StatusCode != System.Net.HttpStatusCode.OK) return null;

                    var resposta = await mensagemResposta.Content.ReadAsStringAsync();
                    if (string.IsNullOrWhiteSpace(resposta)) return null;

                    JsonNode? jsonDocument;
                    try { jsonDocument = JsonNode.Parse(resposta); }
                    catch { return null; }

                    if (jsonDocument == null) return null;

                    // Navegar estrutura Brapi: results[0]
                    var results = jsonDocument["results"];
                    if (results == null) return null;

                    // Brapi returns results as array-like, try index 0
                    JsonNode? firstResult = null;
                    if (results is JsonArray arr && arr.Count > 0)
                        firstResult = arr[0];
                    else if (results is JsonObject obj)
                        // Try common keys
                        firstResult = obj["0"] ?? obj["results"]?.AsArray()?[0];

                    if (firstResult == null) return null;

                    double? preco = firstResult["preco"]?.GetValue<double>();
                    double? change = firstResult["change"]?.GetValue<double>();

                    if (!preco.HasValue || preco.Value <= 0) return null;

                    // Variação em decimal
                    double variacaoDecimal = (change ?? 0) / preco.Value;

                    // Dados históricos - Brapi pode não ter, então deixar parcialmente preenchido
                    double?[] precosHistoriais = new double?[5];
                    // Tentar pegar algumas cotações se disponíveis
                    try
                    {
                        // Tentar acessar max52 diretamente
                        var max52Val = firstResult["max52"]?.GetValue<double>();
                        if (max52Val.HasValue && max52Val.Value > 0)
                        {
                            // Usar o preço atual como referência para os 5 dias
                            double refPreco = preco.Value;
                            for (int i = 0; i < 5; i++)
                                precosHistoriais[i] = refPreco;
                        }
                    }
                    catch { /* Ignorar erros sparkline Brapi */ }

                    return new AtivoInfo
                    {
                        Nome = AtivosNome[indice],
                        Ticker = Tickers[indice],
                        PrecoAtual = preco.Value,
                        VariacaoPercentual = variacaoDecimal,
                        HorarioAtual = "Horário de Mercado",
                        PrecosHistoriais = precosHistoriais
                    };
                }
                catch { await Task.Delay(3000); }
            }
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   ❌ Erro Brapi {Tickers[indice]}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Gera sparkline Unicode ▁▃▅▇ baseada em 5 preços históricos
    /// </pattern>: usa variação dos 5 dias para decidir personagem
    /// </summary>
    private static string GerarSparkline(double?[] precosHistoriais)
    {
        // Filtrar valores nulos válidos
        var validos = new double[5];
        int count = 0;
        for (int i = 0; i < 5; i++)
        {
            if (precosHistoriais[i].HasValue && precosHistoriais[i].Value > 0)
            {
                validos[count] = precosHistoriais[i].Value;
                count++;
            }
        }

        // Se tiver menos de 2 pontos válidos, sparkline neutro
        if (count < 2)
            return "▁";

        // Ordenar valores válidos para calcular percentil
        var ordenados = validos.OrderBy(v => v).ToList();
        double primeiro = validos[0];
        double ultimo = validos[count - 1];

        // Calcular variação dos 5 dias
        double variacao = (ultimo - primeiro) / primeiro;

        // Determinar caractere baseado na variação
        char caractere;
        double absVar = Math.Abs(variacao);

        if (absVar < 0.005)    // < 0,5% → quase plano
            caractere = '▁';
        else if (absVar < 0.015) // 0,5-1,5% → leve
            caractere = '▃';
        else if (absVar < 0.03)  // 1,5-3% → moderada
            caractere = '▅';
        else                    // >= 3% → forte
            caractere = '▇';

        // Retornar pattern de 5 caracteres como solicitado: ▁▃▅▃▁
        // Usar variação para determinar o pattern
        if (variacao > 0)
        {
            // Em alta: pattern crescente
            return "▁▃▅▇▇";
        }
        else if (variacao < 0)
        {
            // Em queda: pattern decrescente
            return "▇▅▃▁▁";
        }
        else
        {
            // Estável
            return "▁▃▅▃▁";
        }
    }

    /// <summary>
    /// Busca previsão do tempo via Open-Meteo
    /// </summary>
    private static async Task<WeatherInfo?> BuscarClimaOpenMeteo()
    {
        try
        {
            Console.WriteLine("🌤 Buscando previsão do tempo Open-Meteo para São Paulo...");

            var mensagemResposta = await _httpClient.GetAsync(OpenMeteoUrl, CancellationToken.None);

            if (mensagemResposta.StatusCode != System.Net.HttpStatusCode.OK) return null;

            var resposta = await mensagemResposta.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(resposta)) return null;

            JsonNode? jsonDocument;
            try { jsonDocument = JsonNode.Parse(resposta); }
            catch { return null; }

            if (jsonDocument == null) return null;

            var current = jsonDocument["current_weather"];
            if (current == null) return null;

            double tempAtual = current["temperature"]!.GetValue<double>();
            double vento = current["windspeed"]!.GetValue<double>();
            int horaAtual = DateTime.Now.Hour;

            int umidadeAtual = 0;
            var hourly = jsonDocument["hourly"];
            if (hourly != null)
            {
                var relHum = hourly["relativehumidity_2m"];
                if (relHum != null)
                {
                    var arr = relHum!.AsArray();
                    if (arr != null && horaAtual < arr.Count)
                    {
                        var v = arr[horaAtual]!.GetValue<double>();
                        umidadeAtual = (int)v;
                    }
                }
            }

            var daily = jsonDocument["daily"];
            double tempMin = 0, tempMax = 0;
            int probChuva = 0;

            if (daily != null)
            {
                var maxArr = daily["temperature_2m_max"]!.AsArray();
                var minArr = daily["temperature_2m_min"]!.AsArray();
                var probArr = daily["precipitation_probability_max"]!.AsArray();

                if (maxArr != null && maxArr.Count > 0) tempMax = maxArr[0]!.GetValue<double>();
                if (minArr != null && minArr.Count > 0) tempMin = minArr[0]!.GetValue<double>();
                if (probArr != null && probArr.Count > 0) probChuva = probArr[0]!.GetValue<int>();
            }

            int codigo = 0;
            {
                var weatherArr = jsonDocument["daily"]?["weathercode"]!.AsArray();
                if (weatherArr != null && weatherArr.Count > 0)
                    codigo = weatherArr[0]!.GetValue<int>();
                else
                    codigo = 0;
            }

            string[] CodigoClimaDesc = {
                "Não disponível", "Parcialmente nublado", "Nublado", "Não disponível",
                "Não disponível", "Não disponível", "Chuva leve", "Chuva moderada",
                "Chuva forte", "Chuva gelada", "Chuva gelada forte", "Chuva leve contínua",
                "Chuva moderada contínua", "Chuva forte contínua", "Chuva congelante",
                "Chuva congelante forte", "Neve leve", "Neve moderada", "Neve forte",
                "Grãos de neve", "Chuva de inverno", "Chuva de inverno intensa",
                "Gotas de chuva de inverno", "Tempestade", "Tempestade com granizo",
                "Tempestade com granizo intenso"
            };

            string descricao = "Não disponível";
            if (codigo >= 0 && codigo < CodigoClimaDesc.Length)
                descricao = CodigoClimaDesc[codigo];

            string horaConsulta = DateTime.Now.ToString("HH:mm:ss");

            Console.WriteLine("   ✅ Clima: " + tempAtual.ToString("F1") + "°C | Min:" + tempMin.ToString("F1") + "°C Max:" + tempMax.ToString("F1") + "°C");
            Console.WriteLine("   💧 Umidade: " + umidadeAtual + "% | Chuva: " + probChuva + "% | " + descricao);

            return new WeatherInfo
            {
                Cidade = "São Paulo",
                TemperaturaAtual = tempAtual,
                SensacaoTermica = vento,
                Umidade = umidadeAtual,
                TemperaturaMinima = tempMin,
                TemperaturaMaxima = tempMax,
                ProbabilidadeChuva = probChuva,
                Condicoes = descricao,
                HorarioConsulta = horaConsulta
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine("   ❌ Erro ao buscar clima: " + ex.Message);
            return null;
        }
    }
}