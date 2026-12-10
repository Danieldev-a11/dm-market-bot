using System;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Text;

// Classe para armazenar informações de um ativo
public class AtivoInfo
{
    public string Nome { get; set; } = string.Empty;
    public string Ticker { get; set; } = string.Empty;
    public double PrecoAtual { get; set; }
    public double VariacaoPercentual { get; set; }
    public string HorarioAtual { get; set; } = string.Empty;
    public long? Volume { get; set; }
}

// Classe para fallback Brapi
public class Brapiacao
{
    public string simbolo { get; set; } = "";
    public double? preco { get; set; }
    public double? change { get; set; }
    public string? currencyName { get; set; }
}

// Classe para resposta da Brapi
public class BrapiResponse
{
    public int count { get; set; }
    public List<Brapiacao> results { get; set; } = new List<Brapiacao>();
}

// Classe para informações meteorológicas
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
    // HTTP Client com User-Agent OBRIGATÓRIO
    private static readonly HttpClient _httpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    static Program()
    {
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    // --- CONFIGURAÇÕES DO TELEGRAM (lidas do .env ou variáveis de ambiente) ---
    private static string? _telegramBotToken;
    private static string? _telegramChatId;

    private static string TelegramBotToken
    {
        get
        {
            _telegramBotToken ??= CarregarDoArquivoEnv("TELEGRAM_BOT_TOKEN");
            return _telegramBotToken ?? Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN") ?? "";
        }
    }

    private static string TelegramChatId
    {
        get
        {
            _telegramChatId ??= CarregarDoArquivoEnv("TELEGRAM_CHAT_ID");
            return _telegramChatId ?? Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID") ?? "";
        }
    }

    // Método para ler do arquivo .env da pasta do projeto
    private static string? CarregarDoArquivoEnv(string chave)
    {
        try
        {
            // Tentar ler da pasta do projeto (3 niveis acima do bin)
            var caminhoProjeto = Path.GetFullPath(Path.Combine("..", "..", "..", ".env"));
            if (File.Exists(caminhoProjeto))
            {
                foreach (var linha in File.ReadAllLines(caminhoProjeto))
                {
                    var parts = linha.Split('=', 2);
                    if (parts.Length == 2 && parts[0].Trim() == chave)
                    {
                        return parts[1].Trim();
                    }
                }
            }
            // Tentar ler do diretório de trabalho atual
            var caminhoAtual = Path.Combine(Environment.CurrentDirectory, ".env");
            if (File.Exists(caminhoAtual))
            {
                foreach (var linha in File.ReadAllLines(caminhoAtual))
                {
                    var parts = linha.Split('=', 2);
                    if (parts.Length == 2 && parts[0].Trim() == chave)
                    {
                        return parts[1].Trim();
                    }
                }
            }
        }
        catch { }
        return null;
    }

    // Tickers para buscar (sem .SA duplicado)
    private static readonly string[] Tickers = { "ROXO34", "NVDC34", "BBDC3", "BPAC11", "SOJA3" };

    // URLs da Yahoo Finance (query1 + ticker + .SA)
    private static readonly string[] YahooUrls = {
        "https://query1.finance.yahoo.com/v8/finance/chart/ROXO34.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/NVDC34.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/BBDC3.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/BPAC11.SA",
        "https://query1.finance.yahoo.com/v8/finance/chart/SOJA3.SA"
    };

    // URL do Open-Meteo para São Paulo
    private const string OpenMeteoUrl = "https://api.open-meteo.com/v1/forecast?latitude=-23.55&longitude=-46.63&current_weather=true&hourly=temperature_2m,relativehumidity_2m,precipitation&daily=temperature_2m_max,temperature_2m_min,weathercode,precipitation_probability_max&timezone=America/Sao_Paulo";

    // Nome dos ativos para exibição
    private static readonly string[] AtivosNome = {
        "Nubank (ROXO34)",
        "NVIDIA BDR (NVDC34)",
        "Bradesco (BBDC3)",
        "BTG Pactual (BPAC11)",
        "Soja (SOJA3)"
    };

    // Contador de requisições
    private static int _requisicoesRealizadas = 0;

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== DM Market Bot - ETAPA 6: Telegram Integrado ===");
        Console.WriteLine(".NET 10.0 - Buscando cotações e clima...");
        Console.WriteLine();

        try
        {
            // Verificar se as credenciais do Telegram foram configuradas
            if (string.IsNullOrEmpty(TelegramBotToken) || string.IsNullOrEmpty(TelegramChatId))
            {
                Console.WriteLine("⚠️ Configure as variáveis de ambiente TELEGRAM_BOT_TOKEN e TELEGRAM_CHAT_ID");
                Console.WriteLine("   (adicione no arquivo .env ou como variáveis de ambiente do sistema)");
                Console.WriteLine("   Bot continuará funcionando para consulta local, mas não enviará mensagens.");
                Console.WriteLine();
            }

            // Buscar cotações de todos os ativos uma por uma
            var todosOsAtivos = new AtivoInfo?[Tickers.Length];

            for (int i = 0; i < Tickers.Length; i++)
            {
                var ativo = await BuscarCotacaoUnica(i);
                todosOsAtivos[i] = ativo;

                if (i < Tickers.Length - 1)
                {
                    Console.WriteLine($"⏱ Aguardando 1s antes da próxima requisição...");
                    await Task.Delay(1000);
                }
            }

            // Buscar previsão do tempo
            WeatherInfo? clima = await BuscarClimaOpenMeteo();

            // Exibir resultados - Cotações
            Console.WriteLine("\n" + new string('=', 50));
            Console.WriteLine("COTAÇÕES ATUAIS DAS ACTIONS:");
            Console.WriteLine(new string('=', 50));

            for (int i = 0; i < todosOsAtivos.Length; i++)
            {
                if (todosOsAtivos[i] != null)
                {
                    Console.WriteLine($"{AtivosNome[i],-20} | " +
                                      $"R$ {todosOsAtivos[i].PrecoAtual,8:F2} | " +
                                      $"{todosOsAtivos[i].VariacaoPercentual,6:F2}%");
                }
                else
                {
                    Console.WriteLine($"{AtivosNome[i],-20} | Indisponível");
                }
            }

            // Exibir clima
            Console.WriteLine("\n" + new string('=', 50));
            Console.WriteLine("PREVISÃO DO TEMPO - SÃO PAULO:");
            Console.WriteLine(new string('=', 50));

            if (clima != null)
            {
                Console.WriteLine($"🌍 Cidade: {clima.Cidade}");
                Console.WriteLine($"🌡 Temperatura atual: {clima.TemperaturaAtual,5:F1}°C");
                Console.WriteLine($"🌡 Sensação térmica: {clima.SensacaoTermica,5:F1}°C");
                Console.WriteLine($"💧 Umidade: {clima.Umidade}%");
                Console.WriteLine($"📉 Mínima: {clima.TemperaturaMinima,5:F1}°C");
                Console.WriteLine($"📈 Máxima: {clima.TemperaturaMaxima,5:F1}°C");
                Console.WriteLine($"🌧 Prob. chuva: {clima.ProbabilidadeChuva}%");
                Console.WriteLine($"⛅ Condições: {clima.Condicoes}");
                Console.WriteLine($"⏰ Consulta: {clima.HorarioConsulta}");
            }
            else
            {
                Console.WriteLine("⚠️ Dados climáticos indisponíveis");
            }

            Console.WriteLine(new string('=', 50));
            Console.WriteLine($"\nTotal de requisições realizadas: {_requisicoesRealizadas}");

            // ENVIAR MENSAGEM PARA O TELEGRAM (se as credenciais estiverem configuradas)
            if (!string.IsNullOrEmpty(TelegramBotToken) && !string.IsNullOrEmpty(TelegramChatId))
            {
                await EnviarMensagemTelegram();
            }
            else
            {
                Console.WriteLine("\n⏭ Envío para Telegram pulado (credenciais não configuradas)");
            }

            Console.WriteLine("\nPróxima etapa: ETAPA 7 - GitHub Actions");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Erro crítico: {ex.Message}");
        }
    }

    /// <summary>
    /// Busca cotação de um ativo UNA POR UM via Yahoo Finance
    /// </summary>
    private static async Task<AtivoInfo?> BuscarCotacaoUnica(int indice)
    {
        try
        {
            var url = YahooUrls[indice];
            _requisicoesRealizadas++;

            Console.WriteLine($"🔍 [{indice + 1}/5] {AtivosNome[indice]} ({Tickers[indice]})");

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

                    if (mensagemResposta.StatusCode != System.Net.HttpStatusCode.OK) { return null; }

                    var resposta = await mensagemResposta.Content.ReadAsStringAsync();
                    if (string.IsNullOrWhiteSpace(resposta)) { return null; }

                    JsonNode? jsonDocument;
                    try { jsonDocument = JsonNode.Parse(resposta); }
                    catch { return null; }

                    var resultNode = jsonDocument?["chart"]?["result"]?[0];
                    if (resultNode == null) { return null; }

                    var meta = resultNode["meta"];
                    if (meta == null) return null;

                    double precoAtual = 0;
                    if (meta["regularMarketPrice"] != null)
                        precoAtual = meta["regularMarketPrice"]!.GetValue<double>();

                    double variacaoPercentual = 0;
                    if (meta["regularMarketChangePercent"] != null)
                        variacaoPercentual = meta["regularMarketChangePercent"]!.GetValue<double>();

                    Console.WriteLine($"   ✅ {Tickers[indice]}: R$ {precoAtual:F2} ({variacaoPercentual:+#0.00}%)");

                    return new AtivoInfo
                    {
                        Nome = AtivosNome[indice],
                        Ticker = Tickers[indice],
                        PrecoAtual = precoAtual,
                        VariacaoPercentual = variacaoPercentual,
                        HorarioAtual = "Horário de Mercado"
                    };
                }
                catch { await Task.Delay(3000); }
            }
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   ❌ Erro {Tickers[indice]}: {ex.Message}");
            return null;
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

            if (mensagemResposta.StatusCode != System.Net.HttpStatusCode.OK) { return null; }

            var resposta = await mensagemResposta.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(resposta)) return null;

            JsonNode? jsonDocument;
            try { jsonDocument = JsonNode.Parse(resposta); }
            catch { return null; }

            if (jsonDocument == null) return null;

            // Dados atuais
            var current = jsonDocument["current_weather"];
            if (current == null) return null;

            double tempAtual = current["temperature"]?.GetValue<double>() ?? 0;
            double vento = current["windspeed"]?.GetValue<double>() ?? 0;
            int horaAtual = DateTime.Now.Hour;

            // Dados horários para umidade
            var hourly = jsonDocument["hourly"];
            int umidadeAtual = 0;
            if (hourly != null && hourly["relativehumidity_2m"] != null)
            {
                var umidadeArray = hourly["relativehumidity_2m"]?.AsArray();
                if (umidadeArray != null && umidadeArray.Count > horaAtual)
                    umidadeAtual = umidadeArray[horaAtual]?.GetValue<int>() ?? 0;
            }

            // Dados diários
            var daily = jsonDocument["daily"];
            double tempMin = 0, tempMax = 0;
            int probChuva = 0;

            if (daily != null)
            {
                var maxArr = daily["temperature_2m_max"]?.AsArray();
                var minArr = daily["temperature_2m_min"]?.AsArray();
                var probArr = daily["precipitation_probability_max"]?.AsArray();

                if (maxArr != null && maxArr.Count > 0) tempMax = maxArr[0]?.GetValue<double>() ?? 0;
                if (minArr != null && minArr.Count > 0) tempMin = minArr[0]?.GetValue<double>() ?? 0;
                if (probArr != null && probArr.Count > 0) probChuva = probArr[0]?.GetValue<int>() ?? 0;
            }

            // Código do clima
            int codigo = 0;
            try { codigo = jsonDocument["daily"]?["weathercode"]?.AsArray()[0]?.GetValue<int>() ?? 0; }
            catch { }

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

            Console.WriteLine($"   ✅ Clima: {tempAtual,5:F1}°C | Min:{tempMin,5:F1}°C Max:{tempMax,5:F1}°C");
            Console.WriteLine($"   💧 Umidade: {umidadeAtual}% | Chuva: {probChuva}% | {descricao}");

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
            Console.WriteLine($"   ❌ Erro ao buscar clima: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Envia mensagem para o Telegram via Bot API
    /// </summary>
    private static async Task EnviarMensagemTelegram()
    {
        try
        {
            using var client = new HttpClient();

            // Montar mensagem simples - apenas teste
            var msg = "TESTE DM Market Bot";

            // Montar URL completa com parâmetros
            // NOTE: A API do Telegram usa 'text', não 'texto'!
            var telegramUrl = "https://api.telegram.org/bot" + TelegramBotToken + "/sendMessage?text=" + Uri.EscapeDataString(msg) + "&chat_id=" + TelegramChatId;

            // DEPURAR: escrever no console
            Console.WriteLine("🔍 Texto a ser enviado: " + msg);
            Console.WriteLine("🔍 URL completa: " + telegramUrl);

            // Enviar usando GET request diretamente na URL
            var response = await client.GetAsync(telegramUrl);

            // Verificar resposta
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
            Console.WriteLine("❌ Erro ao enviar mensagem para Telegram: " + ex.Message);
        }
    }
}