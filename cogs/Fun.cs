using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DiscordBot.Cogs
{
    public class Fun : InteractionModuleBase<SocketInteractionContext> {
        private static readonly Random _rng = new Random();

        // ===== /dice command =====
        [SlashCommand("dice", "Rolls a dice")]
        public async Task DiceAsync()
        {
            int roll = _rng.Next(1, 7);
            await RespondAsync($"🎲 You rolled a {roll}!");
        }

        // ===== /rps command =====
        [SlashCommand("rps", "Play rock, paper, scissors")]
        public async Task RockPaperScissorsAsync()
        {
            // Build select menu
            var options = new List<SelectMenuOptionBuilder>
            {
                new SelectMenuOptionBuilder().WithLabel("Rock").WithDescription("You choose rock").WithValue("rock"),
                new SelectMenuOptionBuilder().WithLabel("Paper").WithDescription("You choose paper").WithValue("paper"),
                new SelectMenuOptionBuilder().WithLabel("Scissors").WithDescription("You choose scissors").WithValue("scissors"),
            };

            var menu = new SelectMenuBuilder()
                .WithPlaceholder("Choose your option: ")
                .WithCustomId("rps_select")
                .WithMinValues(1)
                .WithMaxValues(1)
                .WithOptions(options);

            var component = new ComponentBuilder().WithSelectMenu(menu);

            await RespondAsync("Choose your option: ", components: component.Build());
        }
    }

    // ===== Component handler =====
    public class ComponentHandler
    {
        private static readonly Random _rng = new Random();

        public static async Task HandleSelect(SocketMessageComponent component)
        {
            if (component.Data.CustomId != "rps_select") return;

            string userChoice = component.Data.Values.First().ToLower();

            var choices = new Dictionary<string, int>
            {
                { "rock", 0 },
                { "paper", 1 },
                { "scissors", 2 }
            };

            int userIndex = choices[userChoice];
            string botChoice = new List<string>(choices.Keys)[_rng.Next(0, 3)];
            int botIndex = choices[botChoice];

            var embed = new EmbedBuilder().WithAuthor(component.User).WithColor(Color.LightGrey);

            int winner = (3 + userIndex - botIndex) % 3;

            if (winner == 0)
            {
                embed.WithDescription($"***That was a draw!***\nYou chose {userChoice} and I chose {botChoice}")
                     .WithColor(Color.Orange);
            }
            else if (winner == 1)
            {
                embed.WithDescription($"***You won!***\nYou chose {userChoice} and I chose {botChoice}")
                     .WithColor(Color.Green);
            }
            else
            {
                embed.WithDescription($"**You lost!**\nYou chose {userChoice} and I chose {botChoice}")
                     .WithColor(Color.Red);
            }

            await component.UpdateAsync(msg =>
            {
                msg.Embed = embed.Build();
                msg.Components = new ComponentBuilder().Build();
            });
        }
    }
}