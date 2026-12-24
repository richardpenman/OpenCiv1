# Bots and the arena

A bot plays one of the computer's civilizations. The arena plays whole games between two bots and says which is stronger.
It needs no original game files and no window; a game takes a few seconds.

```bash
dotnet build tests/Arena -c Release
tests/Arena/bin/Release/net8.0/Arena --bots classic random --worlds 10
```

| Option | Meaning |
|---|---|
| `--bots A B` | the two bots (`classic`, `random` and `builder`; default: classic against itself) |
| `--worlds N` | the number of worlds; each is played twice, the second time with the seats swapped |
| `--civs 3-7` | civilizations in a game, half for each bot (default 6) |
| `--turns N` | the last turn (default 600) |
| `--difficulty 0-4` | default 3 (King): the computer then pays the same costs as a human |
| `--seed N` | the first world |
| `--verify` | checks the arena itself: a game played again is the same, and `classic` plays exactly as the game without bots |

A spaceship that arrives wins the game; otherwise the highest score does, counted as the game itself ranks the players.
"A's share of the score" is the finer measure: 50% is even, and a difference below two standard errors may be chance.

The barbarians take the human's place, so all civilizations play by the same rules. The original's AI has some rules
that are about the human alone (it gangs up on a strong human, for example); those do nothing here.

## Writing a bot

Derive from `ClassicBot` (`src/Game/Bots/`), override the decisions to make differently, and leave the rest to the
original's AI by returning `Classic`. Add the bot to `BotList`.

```csharp
public class ScienceBot : ClassicBot
{
	public override string Name => "science";

	public override (int Tax, int Science) ChooseRates(GameView view) => view.Coins > 100 ? (2, 8) : (6, 4);
}
```

`GameView` shows what the civilization knows: its own units and cities, the squares it has seen, and the others' units it
can see. An answer the game does not allow is ignored, and the original's AI decides instead.

To play against a bot in the game itself, start the game with the environment variable `OPENCIV1_BOT`, for example
`OPENCIV1_BOT=builder dotnet run --project src`: all the computer's civilizations then use it.
