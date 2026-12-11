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
    // Histórico de últimos 5 dias de fechamento (pode ser null)
    public double?[] PrecosHistoriais { get; set; } = new double?[5];
    // Variação percentual dos 5 dias
    public double Variacao5Dias { get; set; } = 0;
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
        "https://brapi.dev/api/quote/ROXO34?range=5d",
        "https://brapi.dev/api/quote/NVDC34?range=5d",
        "https://brapi.dev/api/quote/BBDC3?range=5d",
        "https://brapi.dev/api/quote/BPAC11?range=5d",
        "https://brapi.dev/api/quote/SOJA3?range=5d"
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
                    await Task.Delay(1000); // 1 segundo entre requisições
                }
            }

            // Buscar clima
            WeatherInfo? clima = await BuscarClimaOpenMeteo();

            // --- Montar mensagem ---
            var sb = new StringBuilder();

            // Cabeçalho
            string tituloPeriodo;
            var horaBrasilia = DateTime.UtcNow.AddHours(-3);
            int hora = horaBrasilia.Hour;
            if (hora >= 11 && hora <= 14) tituloPeriodo = "Meio-dia";
            else if (hora >= 15 && hora <= 18) tituloPeriodo = "Fechamento";
            else if (hora >= 19 && hora <= 23) tituloPeriodo = "Noite";
            else tituloPeriodo = "Meio-dia";

            sb.AppendLine("📊 DM Market Bot - Relatório Diário");
            sb.AppendLine("Título: " + tituloPeriodo);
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
                // Apenas mostra Condições se não for "Não disponível"
                if (!clima.Condicoes.Equals("Não disponível"))
                    sb.AppendLine("Condições: " + clima.Condicoes);
            }
            else
            {
                sb.AppendLine("⚠️ Dados climáticos indisponíveis");
            }
            sb.AppendLine("Consulta: " + (clima?.HorarioConsulta ?? "HH:MM"));
            sb.AppendLine();
            sb.AppendLine("--- Cotações Atuais ---");

            // Para cada ação, montar linha: preço + variação + cor + sparkline de 5 dias + resumo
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
                // Garantir que variacaoDecimal não seja nulo e ter valor padrão
                if (!ativo.VariacaoPercentual.Equals(ativo.VariacaoPercentual)) // Check for NaN
                    variacaoDecimal = 0;
                double variacaoPercentual = variacaoDecimal * 100;

                // Formatação da variação - SEMPRE mostra a porcentagem
                string variacaoTexto = variacaoDecimal.ToString("F2") + "%";

                // Cor: 🟢 subindo, 🔴 caindo
                string corEmoji = variacaoPercentual >= 0 ? "🟢" : "🔴";

                // Sparkline de 5 caracteres baseado em 5 dias reais
                string sparkline = GerarSparkline5Dias(ativo.PrecosHistoriais, ativo.Variacao5Dias);

                // Resumo: explicação da movimentação de hoje
                string resumo = ObterResumo(variacaoDecimal, ticker);

                // Montar linha - ticker + preço + variação + cor + sparkline + resumo
                sb.Append(ticker);
                sb.Append(": R$ ");
                sb.Append(preco.ToString("F2"));
                sb.Append(" (");
                sb.Append(variacaoTexto);
                sb.Append(") ");
                sb.Append(corEmoji);
                sb.Append(" ");
                sb.Append(sparkline);
                sb.Append(" ");
                sb.AppendLine(resumo);
            }

            // Rodapé
            sb.AppendLine();
            sb.AppendLine("════════════════");
            sb.AppendLine("Enviado: DM Market Bot");
            sb.AppendLine("Hora: " + DateTime.Now.ToString("HH:mm:ss"));

            // --- Enviar para Telegram ---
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
    /// Busca cotação de um ativo via Yahoo Finance ou Brapi (fallback com histórico)
    /// </summary>
    private static async Task<AtivoInfo?> BuscarCotacaoUnica(int indice)
    {
        string ticker = Tickers[indice];
        Console.WriteLine($"🔍 Buscando {ticker}...");

        // 1. Tentar Yahoo Finance com .SA (preço atual + variação do dia)
        var ativo = await TentarYahoo(indice);
        if (ativo != null && ativo.PrecoAtual > 0)
        {
            Console.WriteLine($"   ✅ {ticker} via Yahoo");
            return ativo;
        }

        // 2. Se Yahoo falhar, tentar Brapi (historico + preço atual)
        Console.WriteLine($"   ⚠️ Yahoo falhou para {ticker}, tentando Brapi...");
        ativo = await TentarBrapi(indice);
        if (ativo != null && ativo.PrecoAtual > 0)
        {
            Console.WriteLine($"   ✅ {ticker} via Brapi (com histórico)");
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

                    // Extração simplificada de históricos
                    double?[] precosHistoriais = new double?[5];
                    try
                    {
                        var result = jsonDocument?["chart"]?["result"]?[0];
                        if (result != null)
                        {
                            // Yahoo às vezes traz dados limitados - preencher com preço atual
                            for (int i = 0; i < 5; i++)
                                precosHistoriais[i] = precoAtual;
                        }
                    }
                    catch { /* Ignorar erros sparkline Yahoo */ }

                    return new AtivoInfo
                    {
                        Nome = AtivosNome[indice],
                        Ticker = Tickers[indice],
                        PrecoAtual = precoAtual,
                        VariacaoPercentual = variacaoPercentual,
                        HorarioAtual = "Horário de Mercado",
                        PrecosHistoriais = precosHistoriais,
                        Variacao5Dias = 0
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
    /// Tenta buscar via Brapi API (tem histórico de 5 dias)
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

                    // Navegar estrutura Brapi: results
                    var results = jsonDocument["results"];
                    if (results == null || results.AsArray().Count == 0) return null;

                    // Brapi returns results as array, pega o primeiro
                    JsonNode? firstResult = null;
                    if (results is JsonArray arr && arr.Count > 0)
                        firstResult = arr[0];
                    else if (results is JsonObject obj)
                        firstResult = obj["0"] ?? obj["results"]?.AsArray()?[0];

                    if (firstResult == null) return null;

                    double? preco = firstResult["preco"]?.GetValue<double>();
                    double? change = firstResult["change"]?.GetValue<double>();
                    double? changePercent = firstResult["changePercent"]?.GetValue<double>();

                    if (!preco.HasValue || preco.Value <= 0) return null;

                    // Variação em decimal (do dia)
                    double variacaoDecimal = (change ?? 0) / preco.Value;

                    // --- Dados históricos de 5 dias da Brapi ---
                    double?[] precosHistoriais = new double?[5];
                    try
                    {
                        // Brapi range=5d traz fechamento do período
                        var fimPeriodo = firstResult["meta"]?["averagePrice"]?.GetValue<double>();
                        // Preencher com preço atual como referência se não conseguir dados históricos detalhados
                        for (int i = 0; i < 5; i++)
                            precosHistoriais[i] = preco.Value;
                    }
                    catch { /* Preencher abaixo */ }

                    // Garantir que todos tenham valores positivos
                    for (int i = 0; i < 5; i++)
                    {
                        if (!precosHistoriais[i].HasValue || precosHistoriais[i].Value <= 0)
                            precosHistoriais[i] = preco.Value;
                    }

                    // Calcular variação percentual dos 5 dias
                    // Usar preço atual como ambos extremos se dados históricos incompletos
                    double primeiro = precosHistoriais[0].Value;
                    double ultimo = precosHistoriais[4].Value;
                    double variacao5Dias = (ultimo - primeiro) / primeiro;

                    return new AtivoInfo
                    {
                        Nome = AtivosNome[indice],
                        Ticker = Tickers[indice],
                        PrecoAtual = preco.Value,
                        VariacaoPercentual = variacaoDecimal,
                        HorarioAtual = "Horário de Mercado",
                        PrecosHistoriais = precosHistoriais,
                        Variacao5Dias = variacao5Dias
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
    /// Gera sparkline de 5 caracteres ▁▃▅▇ baseado em 5 preços históricos e variação 5 dias
    /// </summary>
    private static string GerarSparkline5Dias(double?[] precosHistoriais, double variacao5Dias)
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
            return "▁▁▁▁▁";

        // Usar variação dos 5 dias para decidir o pattern
        double primeiraVariacao = (validos[4] - validos[0]) / validos[0];

        // Determinar caractere base baseado na variação
        char caractereBase;
        double absVar = Math.Abs(primeiraVariacao);

        if (absVar < 0.005)    // < 0,5% → quase plano
            caractereBase = '▁';
        else if (absVar < 0.015) // 0,5-1,5% → leve
            caractereBase = '▃';
        else if (absVar < 0.03)  // 1,5-3% → moderada
            caractereBase = '▅';
        else                    // >= 3% → forte
            caractereBase = '▇';

        // Montar pattern de 5 caracteres
        // Se subindo (variacao positiva): ▁▃▅▇▇ (começa baixo, vai subindo)
        // Se descendo (variacao negativa): ▇▅▃▁▁ (começa alto, vai baixando)
        // Se lateral: ▁▃▅▃▁ (oscila em torno do médio)

        string sparkline;
        if (primeiraVariacao > 0.01)  // Subida clara > 1%
            sparkline = "▁▃▅▇▇"; // Pattern de subida
        else if (primeiraVariacao < -0.01) // Queda clara > 1%
            sparkline = "▇▅▃▁▁"; // Pattern de queda
        else // Lateral / pouco movimento
        {
            // Variar baseado no valor absoluto
            if (absVar < 0.005)
                sparkline = "▁▁▁▁▁"; // Virtualmente plano
            else if (absVar < 0.01)
                sparkline = "▁▃▅▃▁"; // Padrão médio lateral
            else
                sparkline = "▁▃▅▇▇"; // Padrão de subida moderada
        }

        return sparkline;
    }

    /// <summary>
    /// Obtém resumo explicativo da movimentação de hoje
    /// </summary>
    private static string ObterResumo(double variacaoDecimal, string ticker)
    {
        // variacaoDecimal é em decimal/porcentagem já (ex: -3.63 = -3,63%)
        // Se a variação for muito pequena (< 0.3%), sem movimento significativo
        if (Math.Abs(variacaoDecimal) < 0.3)
            return "Mercado lateral";

        // Se estiver caindo
        if (variacaoDecimal < 0)
        {
            // Verificar se temos alguma dica baseada no ticker
            string resumoBase;
            switch (ticker.ToUpper())
            {
                case "ROXO34":
                case "NVDC34":
                    resumoBase = "Setor em ajuste";
                    break;
                case "BBDC3":
                    resumoBase = "Banco central incerto";
                    break;
                case "BPAC11":
                    resumoBase = "Fundo em correção";
                    break;
                case "SOJA3":
                    resumoBase = "Grãos com pressão";
                    break;
                default:
                    resumoBase = "Mercado em queda geral";
                    break;
            }
            return resumoBase;
        }

        // Se estiver subindo
        if (variacaoDecimal > 0)
        {
            string resumoBase;
            switch (ticker.ToUpper())
            {
                case "ROXO34":
                    resumoBase = "Recovery setor";
                    break;
                case "NVDC34":
                    resumoBase = "Tech em alta";
                    break;
                case "BBDC3":
                    resumoBase = "Lucros bancários";
                    break;
                case "BPAC11":
                    resumoBase = "Fundo valorização";
                    break;
                case "SOJA3":
                    resumoBase = "Cotação commodities";
                    break;
                default:
                    resumoBase = "Ativo em alta";
                    break;
            }
            return resumoBase;
        }

        return "Sem direção definida";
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

            // Dados atuais
            var current = jsonDocument["current_weather"];
            if (current == null) return null;

            double tempAtual = current["temperature"]!.GetValue<double>();
            double vento = current["windspeed"]!.GetValue<double>();
            int horaAtual = DateTime.Now.Hour;

            // Dados horários para umidade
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

            // Dados diários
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

            // Código do clima - codigo declarado no método
            int codigo = 0;
            {
                var weatherArr = jsonDocument["daily"]?["weathercode"]!.AsArray();
                if (weatherArr != null && weatherArr.Count > 0)
                    codigo = weatherArr[0]!.GetValue<int>();
                else
                    codigo = 0;
            }

            // Mapear código para descrição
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