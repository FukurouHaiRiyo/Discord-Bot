using Discord.Interactions;
using System.Threading.Tasks;

namespace DiscordBot.Cogs
{
    public class General : InteractionModuleBase<SocketInteractionContext>
    {
        [SlashCommand("userinfo", "Shows info about yourself.")]
        public async Task UserInfoAsync()
        {
            var user = Context.User;
            await RespondAsync($"👤 User: {user.Username}\n🆔 ID: {user.Id}");
        }

        [SlashCommand("serverinfo", "Shows info about the server.")]
        public async Task ServerInfoAsync()
        {
            var guild = Context.Guild;
            await RespondAsync($"🏰 Server: {guild.Name}\n👥 Members: {guild.MemberCount}");
        }
    }
}