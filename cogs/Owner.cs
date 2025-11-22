using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace DiscordBot.cogs
{
    [Group("owner", "Owner-only bot management commands")]
    public class Owner: InteractionModuleBase<SocketInteractionContext>
    {
        private readonly DiscordSocketClient _client;
        private readonly InteractionService _interactionService;

        public Owner(DiscordSocketClient client, InteractionService interactionService)
        {
            _client = client;
            _interactionService = interactionService;
        }

        private bool isOwner(SocketUser user)
        {
            ulong ownerId = 826523701184954478;
            return user.Id == ownerId;
        }

        // =============================
        // SYNC SLASH COMMANDS
        // =============================
        [SlashCommand("sync", "Syncs slash commands globally or locally")]
        public async Task SyncAsync(string scope = "global")
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            if (scope.ToLower() == "global")
            {
                await _interactionService.RegisterCommandsGloballyAsync();
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription("✅ Synced global slash commands.")
                    .WithColor(Color.Green)
                    .Build());
            }
            else if (scope.ToLower() == "local" || scope.ToLower() == "guild")
            {
                await _interactionService.RegisterCommandsToGuildAsync(Context.Guild.Id);
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription("✅ Synced guild slash commands.")
                    .WithColor(Color.Green)
                    .Build());
            }
            else
            {
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription("❌ The scope must be `global` or `guild`.")
                    .WithColor(Color.Red)
                    .Build());
            }
        }

        // =============================
        // UNSYNC COMMANDS
        // =============================
        [SlashCommand("unsync", "Unsyncs slash commands globally or in this scope")]
        public async Task UnsyncAsync(string scope = "global")
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            if (scope.ToLower() == "global")
            {
                // Remove all modules globally
                foreach (var module in _interactionService.Modules)
                {
                    await _interactionService.RemoveModuleAsync(module);
                }
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription("🧹 Globally unsynced slash commands.")
                    .WithColor(Color.LightGrey)
                    .Build());
            }
            else if (scope.ToLower() == "guild")
            {
                // Remove all modules from this guild
                foreach (var module in _interactionService.Modules)
                {
                    await _interactionService.RemoveModulesFromGuildAsync(Context.Guild.Id, module);
                }
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription($"🧹 Unsynced slash commands in **{Context.Guild.Name}**.")
                    .WithColor(Color.LightGrey)
                    .Build());
            }
            else
            {
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription("❌ The scope must be `global` or `guild`.")
                    .WithColor(Color.Red)
                    .Build());
            }
        }

        // =============================
        // LOAD / UNLOAD / RELOAD COGS
        // =============================
        [SlashCommand("load", "Loads a cog (module)")]
        public async Task LoadAsync(string cog)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            try
            {
                await _interactionService.AddModulesAsync(typeof(Owner).Assembly, null);
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription($"✅ Loaded cog `{cog}`.")
                    .WithColor(Color.Green)
                    .Build());
            }
            catch (Exception ex)
            {
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription($"❌ Failed to load cog `{cog}`.\n```{ex.Message}```")
                    .WithColor(Color.Red)
                    .Build());
            }
        }

        [SlashCommand("unload", "Unloads a cog (module)")]
        public async Task UnloadAsync(string cog)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            try
            {
                var module = _interactionService.Modules.FirstOrDefault(m => m.Name.Equals(cog, StringComparison.OrdinalIgnoreCase));
                if (module != null)
                {
                    await _interactionService.RemoveModuleAsync(module);
                    await RespondAsync(embed: new EmbedBuilder()
                        .WithDescription($"🧩 Unloaded cog `{cog}`.")
                        .WithColor(Color.Green)
                        .Build());
                }
                else
                {
                    await RespondAsync(embed: new EmbedBuilder()
                        .WithDescription($"❌ Cog `{cog}` not found.")
                        .WithColor(Color.Red)
                        .Build());
                }
            }
            catch (Exception ex)
            {
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription($"❌ Failed to unload cog `{cog}`.\n```{ex.Message}```")
                    .WithColor(Color.Red)
                    .Build());
            }
        }

        [SlashCommand("reload", "Reloads a cog (module)")]
        public async Task ReloadAsync(string cog)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            try
            {
                var module = _interactionService.Modules.FirstOrDefault(m => m.Name.Equals(cog, StringComparison.OrdinalIgnoreCase));
                if (module != null)
                {
                    await _interactionService.RemoveModuleAsync(module);
                }

                await _interactionService.AddModulesAsync(typeof(Owner).Assembly, null);

                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription($"🔁 Reloaded cog `{cog}`.")
                    .WithColor(Color.Green)
                    .Build());
            }
            catch (Exception ex)
            {
                await RespondAsync(embed: new EmbedBuilder()
                    .WithDescription($"❌ Failed to reload cog `{cog}`.\n```{ex.Message}```")
                    .WithColor(Color.Red)
                    .Build());
            }
        }

        // =============================
        // SET STATUS
        // =============================
        [SlashCommand("set_status", "Sets the bot's status")]
        public async Task SetStatusAsync(string status)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            var embed = new EmbedBuilder()
                .WithDescription($"💬 Status set to: `{status}`")
                .WithColor(Color.Blue)
                .Build();

            await _client.SetGameAsync(status);

            await RespondAsync(embed: embed);

            File.WriteAllText("data.json", JsonSerializer.Serialize(status));
        }

        // =============================
        // SAY
        // =============================
        [SlashCommand("say", "Makes the bot say something")]
        public async Task SayAsync(string message)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            await RespondAsync(message);
        }

        // =============================
        // SEND DM
        // =============================
        public async Task SendMessageAsync(SocketUser user, string message)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            try
            {
                var dm = await user.CreateDMChannelAsync();
                await dm.SendMessageAsync(message);
                await RespondAsync($"✅ Message sent to {user.Username}.");
            }
            catch
            {
                await RespondAsync($"⚠️ Could not send a message to {user.Username}.");
            }
        }

        // =============================
        // SEND CHANNEL MESSAGE
        // =============================
        [SlashCommand("send_channel_message", "Sends a message to a text channel")]
        public async Task SendChannelMessageAsync(ITextChannel channel, string message)
        {
            if (!isOwner(Context.User))
            {
                await RespondAsync("❌ You are not the bot owner.", ephemeral: true);
                return;
            }

            await channel.SendMessageAsync(message);
            await RespondAsync($"✅ Message sent to {channel.Mention}.");
        }
    }
}
