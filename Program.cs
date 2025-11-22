using Discord;
using Discord.WebSocket;
using Discord.Interactions;
using dotenv.net;
using Microsoft.Extensions.DependencyInjection;

class Program
{
    private DiscordSocketClient _client = null!;
    private InteractionService _commands = null!;
    private IServiceProvider _services = null!;
    private string? _token;
    private ulong _guildId;

    static async Task Main() => await new Program().RunAsync();

    public async Task RunAsync()
    {
        // ✅ Load .env file automatically
        DotEnv.Load();

        _token = Environment.GetEnvironmentVariable("DISCORD_TOKEN");
        var guildIdStr = Environment.GetEnvironmentVariable("GUILD_ID");

        if (string.IsNullOrWhiteSpace(_token))
        {
            Console.WriteLine("❌ ERROR: DISCORD_TOKEN is missing in .env!");
            return;
        }

        if (!ulong.TryParse(guildIdStr, out _guildId))
        {
            Console.WriteLine("❌ ERROR: GUILD_ID in .env is not a valid ulong!");
            return;
        }

        var config = new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.All,
            AlwaysDownloadUsers = true
        };

        _client = new DiscordSocketClient(config);
        _commands = new InteractionService(_client.Rest);

        _services = new ServiceCollection()
            .AddSingleton(_client)
            .AddSingleton(_commands)
            .BuildServiceProvider();

        _client.Log += LogAsync;
        _commands.Log += LogAsync;

        _client.Ready += RegisterCommandsAsync;

        _client.InteractionCreated += async interaction =>
        {
            try
            {
                var ctx = new SocketInteractionContext(_client, interaction);
                await _commands.ExecuteCommandAsync(ctx, _services);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Error executing command: {ex}");
            }
        };

        // ✅ Load all cogs automatically
        await _commands.AddModulesAsync(typeof(Program).Assembly, _services);

        await _client.LoginAsync(TokenType.Bot, _token);
        await _client.StartAsync();

        await Task.Delay(-1);
    }

    private Task LogAsync(LogMessage msg)
    {
        Console.WriteLine($"[{msg.Source}] {msg.Message}");
        return Task.CompletedTask;
    }

    private async Task RegisterCommandsAsync()
    {
        await _commands.RegisterCommandsToGuildAsync(_guildId);

        Console.WriteLine("✅ Slash commands registered!");
    }
}
