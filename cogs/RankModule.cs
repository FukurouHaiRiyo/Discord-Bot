using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DiscordBot.cogs
{
    public class RankData
    {
        public int Level { get; set; } = 0;
        public int Xp { get; set; } = 0;
    }

    public class RankModule : InteractionModuleBase<SocketInteractionContext>
    {
        private static readonly string DataFilePath = "data/levels.json";
        private static Dictionary<ulong, Dictionary<ulong, RankData>> Data = new();
        private readonly DiscordSocketClient _client;

        private readonly Dictionary<int, ulong> LevelRoles = new()
        {
            { 5, 123456789012345678 },
            { 10, 234567890123456789 },
            { 20, 345678901234567890 }
        };

        public RankModule(DiscordSocketClient client)
        {
            _client = client;
            _client.MessageReceived += OnMessageReceivedAsync;

            if (File.Exists(DataFilePath))
            {
                var json = File.ReadAllText(DataFilePath);
                Data = JsonConvert.DeserializeObject<Dictionary<ulong, Dictionary<ulong, RankData>>>(json)
                       ?? new Dictionary<ulong, Dictionary<ulong, RankData>>();
            }
        }

        private static void SaveData()
        {
            Directory.CreateDirectory("data");
            File.WriteAllText(DataFilePath, JsonConvert.SerializeObject(Data, Formatting.Indented));
        }

        private async Task OnMessageReceivedAsync(SocketMessage message)
        {
            if (message.Author.IsBot || message.Channel is not SocketTextChannel textChannel)
            {
                return;
            }

            ulong guildId = textChannel.Guild.Id;
            ulong userId = message.Author.Id;

            if (!Data.ContainsKey(guildId))
            {
                Data[guildId] = new Dictionary<ulong, RankData>();
            }

            if (!Data[guildId].ContainsKey(userId))
            {
                Data[guildId][userId] = new RankData();
                SaveData();
            }

            var userData = Data[guildId][userId];
            userData.Xp += 1;
            SaveData();

            int xpRequired = 5 * (userData.Level * userData.Level) + 50 * userData.Level + 100;

            if (userData.Xp >= xpRequired)
            {
                userData.Level++;
                SaveData();

                var member = textChannel.Guild.GetUser(userId);
                if (member != null)
                {
                    // 🎉 Public message
                    await textChannel.SendMessageAsync($"{member.Mention} has reached level {userData.Level}!");

                    // Private DM
                    try
                    {
                        var dm = await member.CreateDMChannelAsync();
                        await dm.SendMessageAsync($"🎉 Congratulations {member.Username}, you just reached **level {userData.Level}**!");
                    } catch
                    {
                        Console.WriteLine($"[RankModule] Could not DM {member.Username}.");
                    }

                    // 🏅 Add role if level matches
                    if (LevelRoles.TryGetValue(userData.Level, out ulong roleId))
                    {
                        var role = textChannel.Guild.GetRole(roleId);
                        if (role != null)
                            await member.AddRoleAsync(role);
                    }
                }
            }
        }

        [SlashCommand("rank", "Shows your rank")]
        public async Task RankAsync()
        {
            ulong guildId = Context.Guild.Id;
            ulong userId = Context.User.Id;

            if (!Data.ContainsKey(guildId) || !Data[guildId].ContainsKey(userId))
            {
                await RespondAsync("You don't have a rank yet");
                return;
            }

            var userData = Data[guildId][userId];
            await RespondAsync($"{Context.User.Mention}, you are level {userData.Level} with {userData.Xp} XP!");
        }

        [SlashCommand("leaderboard", "Shows the top 10 users by level.")]
        public async Task LeaderboardAsync()
        {
            ulong guildId = Context.Guild.Id;

            if (!Data.ContainsKey(guildId) || Data[guildId].Count == 0)
            {
                await RespondAsync("No one has a rank yet!");
                return;
            }

            var leaderboard = Data[guildId]
                .OrderByDescending(x => x.Value.Level)
                .ThenByDescending(x => x.Value.Xp)
                .Take(10);

            var embed = new EmbedBuilder()
                .WithTitle($"🏆 Leaderboard for {Context.Guild.Name}")
                .WithColor(Color.Gold);

            int index = 1;
            foreach (var (userId, rankData) in leaderboard)
            {
                var user = Context.Guild.GetUser(userId);
                if (user != null)
                {
                    embed.AddField($"{index}. {user.Username}", $"Level: {rankData.Level} | XP: {rankData.Xp}", false);
                    index++;
                }
            }

            await RespondAsync(embed: embed.Build());
        }

        [SlashCommand("addlevel", "Add level(s) to a user.")]
        [RequireUserPermission(GuildPermission.Administrator)]
        public async Task AddLevelAsync(SocketGuildUser member, int level)
        {
            ulong guildId = Context.Guild.Id;
            ulong userId = member.Id;

            if (!Data.ContainsKey(guildId) || !Data[guildId].ContainsKey(userId))
            {
                await RespondAsync("That user doesn't have a rank yet!");
                return;
            }

            Data[guildId][userId].Level += level;
            SaveData();
            await RespondAsync($"Added {level} level(s) to {member.Mention}!");
        }

        [SlashCommand("addxp", "Add XP to a user.")]
        [RequireUserPermission(GuildPermission.Administrator)]
        public async Task AddXpAsync(SocketGuildUser member, int xp)
        {
            ulong guildId = Context.Guild.Id;
            ulong userId = member.Id;

            if (!Data.ContainsKey(guildId) || !Data[guildId].ContainsKey(userId))
            {
                await RespondAsync("That user doesn't have a rank yet!");
                return;
            }

            Data[guildId][userId].Xp += xp;
            SaveData();
            await RespondAsync($"Added {xp} XP to {member.Mention}!");
        }

        [SlashCommand("remlevel", "Remove level(s) from a user.")]
        [RequireUserPermission(GuildPermission.Administrator)]
        public async Task RemoveLevelAsync(SocketGuildUser member, int level)
        {
            ulong guildId = Context.Guild.Id;
            ulong userId = member.Id;

            if (!Data.ContainsKey(guildId) || !Data[guildId].ContainsKey(userId))
            {
                await RespondAsync("That user doesn't have a rank yet!");
                return;
            }

            Data[guildId][userId].Level -= level;
            SaveData();
            await RespondAsync($"Removed {level} level(s) from {member.Mention}!");
        }

        [SlashCommand("remxp", "Remove XP from a user.")]
        [RequireUserPermission(GuildPermission.Administrator)]
        public async Task RemoveXpAsync(SocketGuildUser member, int xp)
        {
            ulong guildId = Context.Guild.Id;
            ulong userId = member.Id;

            if (!Data.ContainsKey(guildId) || !Data[guildId].ContainsKey(userId))
            {
                await RespondAsync("That user doesn't have a rank yet!");
                return;
            }

            Data[guildId][userId].Xp -= xp;
            SaveData();
            await RespondAsync($"Removed {xp} XP from {member.Mention}!");
        }
    }
}
