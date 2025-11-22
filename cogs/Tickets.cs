using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DiscordBot.cogs
{
    public class Tickets: InteractionModuleBase<SocketInteractionContext>
    {
        // Keep track of who has open tickets
        public static List<ulong> OpenTickets = new();

        // Customize transcript folder
        private static readonly string TranscriptFolder = Path.Combine(AppContext.BaseDirectory, "transcripts");

        // ===== /panel - creates the message with Create Ticket button (owner/staff only) =====
        [SlashCommand("panel", "Create a ticket panel with a Create ticket button (staff only)")]
        [RequireUserPermission(GuildPermission.ManageChannels)]
        public async Task PanelAsync()
        {
            var builder = new ComponentBuilder().WithButton("Create Ticket", "create_ticket", ButtonStyle.Primary, emote: new Emoji("🎫"));
            var embed = new EmbedBuilder().WithTitle("Support").WithDescription("Click the button below to create a private ticket. Our staff will respond as soon as possible.").WithColor(Color.Blue).Build();

            await RespondAsync(embed: embed, components: builder.Build());
        }

        // ===== Button handler for Create Ticket =====
        // This attribute matches the custom id used above.
        [ComponentInteraction("create_ticket")]
        public async Task OnCreateTicketButtonClicked()
        {
            var user = Context.User;
            var guild = Context.Guild as SocketGuild;
            
            if (guild == null)
            {
                await RespondAsync("This command only works in servers", ephemeral: true);    
            }

            if (OpenTickets.Contains(user.Id))
            {
                await RespondAsync("❌ You already have an open ticket.", ephemeral: true);
                return;
            }

            await CreateTicketInternalAsync(user.Id, guild, user.Username);

            // ephemeral confirmation
            await RespondAsync("✅ Your ticket has been created. Check the new channel for staff response.", ephemeral: true);
        }

        // ===== /ticket command (alternative for button) =====
        [SlashCommand("ticket", "Create a ticket")]
        public async Task TicketCommandAsync()
        {
            var user = Context.User;
            var guild = Context.Guild as SocketGuild;
            if (guild == null)
            {
                await RespondAsync("This command only works in servers.", ephemeral: true);
                return;
            }

            if (OpenTickets.Contains(user.Id))
            {
                await RespondAsync("❌ You already have an open ticket.", ephemeral: true);
                return;
            }

            await CreateTicketInternalAsync(user.Id, guild, user.Username);
            await RespondAsync("✅ Your ticket has been created. Check the new channel for staff response.", ephemeral: true);
        }

        // ===== Internal ticket creation logic =====
        private async Task CreateTicketInternalAsync(ulong userId, SocketGuild guild, string username)
        {
            var author = guild.GetUser(userId);

            // Ensure category exists (Tickets)
            var category = guild.CategoryChannels.FirstOrDefault(c => c.Name.Equals("Tickets", StringComparison.OrdinalIgnoreCase));
            if (category == null)
            {
                var restCategory = await guild.CreateCategoryChannelAsync("Tickets");
                category = guild.GetCategoryChannel(restCategory.Id);

                // Deny everyone read by default
                await category.AddPermissionOverwriteAsync(guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
            }

            // Create ticket channel under the category
            var channelName = $"ticket-{userId}";
            var ticketChannel = await guild.CreateTextChannelAsync(channelName, props => props.CategoryId = category.Id);

            // Set permission overwrites: deny everyone, allow user, allow staff (role named "Mod" or containing "mod")
            await ticketChannel.AddPermissionOverwriteAsync(guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
            var member = guild.GetUser(userId);
            if (member != null)
                await ticketChannel.AddPermissionOverwriteAsync(member, new OverwritePermissions(viewChannel: PermValue.Allow, sendMessages: PermValue.Allow));

            var staffRole = guild.Roles.FirstOrDefault(r => r.Name.Equals("Mod", StringComparison.OrdinalIgnoreCase) ||
                                                            r.Name.ToLower().Contains("mod") ||
                                                            r.Name.ToLower().Contains("staff"));
            if (staffRole != null)
                await ticketChannel.AddPermissionOverwriteAsync(staffRole, new OverwritePermissions(viewChannel: PermValue.Allow, sendMessages: PermValue.Allow));

            // Add to open list
            OpenTickets.Add(userId);

            // Post initial message in ticket channel
            var embed = new EmbedBuilder()
                .WithTitle($"Ticket for {username}")
                .WithDescription($"Ticket channel created for {MentionUtils.MentionUser(userId)}. Staff will be with you shortly.\n\n" +
                                 $"Use `/close <reason?>` to close the ticket.")
                .WithColor(Color.Gold)
                .WithTimestamp(DateTimeOffset.UtcNow)
                .Build();

            await ticketChannel.SendMessageAsync(embed: embed);
        }

        // ===== /close [reason] - staff can close any ticket; users can close their own ticket =====
        [SlashCommand("close", "Close a ticket. Staff can close any ticket. Include an optional reason.")]
        public async Task CloseTicketAsync([Summary("reason", "Optional reason for closing")] string reason = null)
        {
            var guild = Context.Guild as SocketGuild;
            if (guild == null)
            {
                await RespondAsync("This command only works in servers.", ephemeral: true);
                return;
            }

            var invoking = Context.User as SocketGuildUser;
            ulong invokingId = Context.User.Id;

            // Determine target ticket: if command used inside ticket channel, get owner by channel name
            var channel = Context.Channel as SocketTextChannel;
            ulong targetUserId = 0;
            bool invokedFromTicketChannel = false;

            if (channel != null && channel.Name.StartsWith("ticket-"))
            {
                invokedFromTicketChannel = true;
                var parts = channel.Name.Split('-', 2);
                if (parts.Length == 2 && ulong.TryParse(parts[1], out var parsedId))
                    targetUserId = parsedId;
            }

            // If staff (ManageChannels) and provided a reason, allow closing any ticket; else if user, they can close own ticket only
            bool isStaff = invoking?.GuildPermissions.ManageChannels ?? false;

            if (!invokedFromTicketChannel)
            {
                // not in ticket channel: only staff can close by providing a target user via mention (not implemented) — reject
                if (!isStaff)
                {
                    await RespondAsync("❌ You can only close your own ticket from inside your ticket channel. Staff can close any ticket.", ephemeral: true);
                    return;
                }

                // For staff closing from elsewhere we could add a parameter to specify target; keep it simple:
                await RespondAsync("❌ To close a specific ticket as staff, run this command inside the ticket channel you want to close.", ephemeral: true);
                return;
            }

            // At this point we have targetUserId from channel
            if (targetUserId == 0)
            {
                await RespondAsync("❌ Could not determine ticket owner from channel name. Ensure channel name is ticket-<userId>.", ephemeral: true);
                return;
            }

            // Check permissions: either owner or staff
            if (!isStaff && invokingId != targetUserId)
            {
                await RespondAsync("❌ You don't have permission to close this ticket.", ephemeral: true);
                return;
            }

            // Gather messages for transcript
            var ticketChannel = channel;
            var messages = await ticketChannel.GetMessagesAsync(limit: 1000).FlattenAsync();
            var ordered = messages.OrderBy(m => m.Timestamp).ToList();

            // Build transcript (simple HTML)
            Directory.CreateDirectory(TranscriptFolder);
            var timeStamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var transcriptFileName = $"ticket-{targetUserId}-{timeStamp}.html";
            var transcriptPath = Path.Combine(TranscriptFolder, transcriptFileName);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<!doctype html>");
            sb.AppendLine("<html><head><meta charset='utf-8'><title>Ticket Transcript</title>");
            sb.AppendLine("<style>body{font-family: Arial, Helvetica, sans-serif; background:#f6f6f6; color:#222;} .msg{padding:8px;margin:8px;border-radius:6px;background:#fff;box-shadow:0 1px 0 rgba(0,0,0,0.04);} .meta{font-size:12px;color:#666;margin-bottom:6px;}</style>");
            sb.AppendLine("</head><body>");
            sb.AppendLine($"<h2>Ticket Transcript - Channel: {ticketChannel.Name}</h2>");
            sb.AppendLine($"<p>Closed by: {Context.User} ({Context.User.Id}) at {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC</p>");
            if (!string.IsNullOrWhiteSpace(reason))
                sb.AppendLine($"<p><strong>Reason:</strong> {System.Net.WebUtility.HtmlEncode(reason)}</p>");
            sb.AppendLine("<hr/>");

            foreach (var msg in ordered)
            {
                var author = msg.Author;
                var time = msg.Timestamp.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss");
                var content = System.Net.WebUtility.HtmlEncode(msg.Content);
                sb.AppendLine("<div class='msg'>");
                sb.AppendLine($"<div class='meta'><strong>{author} </strong> • {time} UTC</div>");
                if (!string.IsNullOrWhiteSpace(content))
                    sb.AppendLine($"<div class='content'>{content}</div>");
                if (msg.Attachments != null && msg.Attachments.Any())
                {
                    foreach (var att in msg.Attachments)
                    {
                        sb.AppendLine($"<div class='attachment'><a href='{System.Net.WebUtility.HtmlEncode(att.Url)}'>{System.Net.WebUtility.HtmlEncode(att.Filename)}</a></div>");
                    }
                }
                sb.AppendLine("</div>");
            }

            sb.AppendLine("</body></html>");
            await File.WriteAllTextAsync(transcriptPath, sb.ToString(), System.Text.Encoding.UTF8);

            // Send transcript to logs channel (if present)
            var logsChannel = guild.TextChannels.FirstOrDefault(c => c.Name.Equals("logs", StringComparison.OrdinalIgnoreCase));
            if (logsChannel != null)
            {
                var embed = new EmbedBuilder()
                    .WithTitle("Ticket Closed")
                    .WithDescription($"Ticket **{ticketChannel.Name}** closed by {Context.User.Mention}")
                    .AddField("Owner", MentionUtils.MentionUser(targetUserId), true)
                    .AddField("Closed by", Context.User.Mention, true)
                    .AddField("Reason", string.IsNullOrWhiteSpace(reason) ? "No reason provided" : reason)
                    .WithColor(Color.DarkGrey)
                    .WithTimestamp(DateTimeOffset.UtcNow)
                    .Build();

                // Upload transcript file
                await logsChannel.SendFileAsync(transcriptPath, embed: embed);
            }

            // Delete the channel
            await ticketChannel.DeleteAsync();

            // Remove from open tickets
            OpenTickets.Remove(targetUserId);

            // Confirm (ephemeral to staff or to owner if they closed)
            await RespondAsync($"✅ Ticket closed and transcript saved ({transcriptFileName}).", ephemeral: true);
        }
        
        // ===== /tickets - staff: list open tickets =====
        [SlashCommand("tickets", "List all open tickets (staff only)")]
        [RequireUserPermission(GuildPermission.ManageChannels)]
        public async Task TicketsListAsync()
        {
            if (OpenTickets.Count == 0)
            {
                await RespondAsync("No open tickets.");
                return;
            }

            var lines = new List<string>();
            foreach (var id in OpenTickets)
            {
                lines.Add($"• <@{id}> (ID: {id})");
            }

            var embed = new EmbedBuilder()
                .WithTitle("Open Tickets")
                .WithDescription(string.Join("\n", lines))
                .WithColor(Color.Blue)
                .WithTimestamp(DateTimeOffset.UtcNow)
                .Build();

            await RespondAsync(embed: embed, ephemeral: true);
        }
    }
}
