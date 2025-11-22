using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace DiscordBot.cogs
{
    public class Moderation : InteractionModuleBase<SocketInteractionContext>
    {
        private readonly string WarnsFile = "data/warns.json";

        // ==========================
        //      SLOWMODE
        // ==========================
        [SlashCommand("slowmode", "Set the slowmode for a channel")]
        [DefaultMemberPermissions(GuildPermission.ManageChannels)]
        public async Task SlowmodeAsync(ITextChannel channel, int seconds)
        {
            if (!(Context.User as SocketGuildUser).GuildPermissions.ManageChannels)
            {
                await RespondAsync("❌ You do not have permission to do that.", ephemeral: true);
                return;
            }

            await channel.ModifyAsync(x => x.SlowModeInterval = seconds);
            await RespondAsync($"✅ Set slowmode to **{seconds}s** in {channel.Mention}");
        }

        // ==========================
        //      PURGE
        // ==========================
        [SlashCommand("purge", "Purge messages in the current channel")]
        [DefaultMemberPermissions(GuildPermission.ManageMessages)]
        public async Task PurgeAsync(int amount)
        {
            var user = Context.User as SocketGuildUser;
            if (!user.GuildPermissions.ManageChannels)
            {
                await RespondAsync("❌ You do not have permission to do that.");
                return;
            }

            // Fetch messages to delete (most recent 'amount' messages)
            var messages = await Context.Channel.GetMessagesAsync(limit: amount + 1).FlattenAsync();
            await (Context.Channel as ITextChannel).DeleteMessageAsync((IMessage)messages);
            var textChannel = Context.Channel as ITextChannel;
            string channelMention = textChannel != null ? textChannel.Mention : $"<#{Context.Channel.Id}>";
            await RespondAsync($"🧹 Purged {amount} messages in {channelMention}");
        }

        // ==========================
        //      LOCK / UNLOCK
        // ==========================
        [SlashCommand("lock", "Lock a text channel")]
        [DefaultMemberPermissions(GuildPermission.ManageChannels)]
        public async Task LockAsync(ITextChannel channel)
        {
            await channel.AddPermissionOverwriteAsync(Context.Guild.EveryoneRole, new OverwritePermissions(sendMessages: PermValue.Deny));
            await RespondAsync($"🔒 Locked {channel.Mention}");
        }

        [SlashCommand("unlock", "Unlock a text channel")]
        [DefaultMemberPermissions(GuildPermission.ManageChannels)]
        public async Task UnlockAsync(ITextChannel channel)
        {
            await channel.AddPermissionOverwriteAsync(Context.Guild.EveryoneRole, new OverwritePermissions(sendMessages: PermValue.Allow));
            await RespondAsync($"🔓 Unlocked {channel.Mention}");
        }

        // ==========================
        //      KICK / BAN / UNBAN
        // ==========================
        [SlashCommand("kick", "Kick a member from the server")]
        [DefaultMemberPermissions(GuildPermission.KickMembers)]
        public async Task KickAsync(IGuildUser member, string reason = "No reason provided")
        {
            await member.KickAsync(reason);
            await RespondAsync($"👢 Kicked {member.Mention}. Reason: {reason}");
        }

        [SlashCommand("ban", "Ban a member from the server")]
        [DefaultMemberPermissions(GuildPermission.BanMembers)]
        public async Task BanAsync(IGuildUser member, string reason = "No reason provided")
        {
            await Context.Guild.AddBanAsync(member, reason: reason);
            await RespondAsync($"🔨 Banned {member.Mention}. Reason: {reason}");
        }

        [SlashCommand("unban", "Unban a member from the server")]
        [DefaultMemberPermissions(GuildPermission.BanMembers)]
        public async Task UnbanAsync(string userId)
        {
            var user = await Context.Client.Rest.GetUserAsync(ulong.Parse(userId));
            await Context.Guild.RemoveBanAsync(user);
            await RespondAsync($"✅ Unbanned {user.Username}");
        }

        // ==========================
        //      MUTE / UNMUTE
        // ==========================
        [SlashCommand("mute", "Mute a member")]
        [DefaultMemberPermissions(GuildPermission.ManageRoles)]
        public async Task MuteAsync(SocketGuildUser member, string reason = "No reason provided")
        {
            var role = Context.Guild.Roles.FirstOrDefault(r => r.Name == "Muted");
            if (role == null)
            {
                var restRole = await Context.Guild.CreateRoleAsync("Muted", permissions: new GuildPermissions(sendMessages: false));
                role = Context.Guild.GetRole(restRole.Id);
                foreach (var ch in Context.Guild.TextChannels)
                    await ch.AddPermissionOverwriteAsync(role, new OverwritePermissions(sendMessages: PermValue.Deny));
            }

            await member.AddRoleAsync(role);
            await RespondAsync($"🔇 Muted {member.Mention}. Reason: {reason}");
        }

        [SlashCommand("unmute", "Unmute a member")]
        [DefaultMemberPermissions(GuildPermission.ManageRoles)]
        public async Task UnmuteAsync(SocketGuildUser member, string reason = "No reason provided")
        {
            var role = Context.Guild.Roles.FirstOrDefault(r => r.Name == "Muted");
            if (role != null)
            {
                await member.RemoveRoleAsync(role);
                await RespondAsync($"🔈 Unmuted {member.Mention}. Reason: {reason}");
            }
            else
            {
                await RespondAsync("⚠️ No Muted role found.");
            }
        }

        // ==========================
        //      WARN SYSTEM
        // ==========================
        [SlashCommand("warn", "Warn a member")]
        [DefaultMemberPermissions(GuildPermission.ManageMessages)]
        public async Task WarnAsync(SocketGuildUser member, string reason = "No reason provided")
        {
            var warns = LoadWarns();
            string guildId = Context.Guild.Id.ToString();
            string memberId = member.Id.ToString();

            if (!warns.ContainsKey(guildId))
                warns[guildId] = new Dictionary<string, List<string>>();

            if (!warns[guildId].ContainsKey(memberId))
                warns[guildId][memberId] = new List<string>();

            warns[guildId][memberId].Add(reason);
            SaveWarns(warns);

            // Try to send dm to the warned person
            try
            {
                var dmChannel = await member.CreateDMChannelAsync();
                await dmChannel.SendMessageAsync(
                    $"⚠️ You have been warned in **{Context.Guild.Name}** by **{Context.User.Username}**.\n" +
                    $"**Reason:** {reason}"
                );
            } catch
            {
                await RespondAsync($"⚠️ Couldn't send a DM to {member.Mention}. They might have DMs disabled.", ephemeral: true);
            }

            await RespondAsync($"⚠️ Warned {member.Mention} for: {reason}");
        }

        [SlashCommand("warns", "Show warns for a member")]
        [DefaultMemberPermissions(GuildPermission.ManageMessages)]
        public async Task WarnsAsync(SocketGuildUser member)
        {
            var warns = LoadWarns();
            string guildId = Context.Guild.Id.ToString();
            string memberId = member.Id.ToString();

            if (warns.ContainsKey(guildId) && warns[guildId].ContainsKey(memberId))
            {
                var reasons = warns[guildId][memberId];
                await RespondAsync($"📋 {member.Mention} has {reasons.Count} warns:\n• {string.Join("\n• ", reasons)}");
            }
            else
            {
                await RespondAsync($"{member.Mention} has no warnings.");
            }
        }

        private Dictionary<string, Dictionary<string, List<string>>> LoadWarns() 
        {
            if (!File.Exists(WarnsFile))
            {
                return new();
            }

            var json = File.ReadAllText(WarnsFile);
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, List<string>>>>(json)
                   ?? new();
        }

        private void SaveWarns(Dictionary<string, Dictionary<string, List<string>>> warns)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WarnsFile)!);
            var json = JsonSerializer.Serialize(warns, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(WarnsFile, json);
        }
    }
}
