using OpenCiv1.Bots.Protocol;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OpenCiv1.Bots
{
	/// <summary>The bot protocol as text: one JSON object a line, the names in snake_case. OpenCiv2 uses the same messages.</summary>
	public static class BotJson
	{
		public static readonly JsonSerializerOptions Format = new()
		{
			PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		};

		// what the protocol requires and Civilization 1 does not have, so that a bot written for OpenCiv2 finds it
		private static readonly (string List, string Key, string Value)[] missing =
		{
			("unit_types", "flags", "0"), ("unit_types", "firepower", "1"), ("unit_types", "obsolete_by", "-1"),
			("advances", "category", "0"), ("advances", "epoch", "0"),
			("others", "leader", "\"\""), ("others", "leader_title", "\"\""), ("others", "attitude", "4"), ("others", "attitude_name", "\"\""),
			("others", "ceasefire", "false"), ("others", "alliance", "false"),
			("cities", "celebrating", "false"),
			("wonders", "city", "null"), ("wonders", "lost", "false")
		};

		public static string Write(object message)
		{
			JsonObject json = JsonSerializer.SerializeToNode(message, message.GetType(), Format)!.AsObject();

			foreach ((string list, string key, string value) in missing)
			{
				if (json[list] is JsonArray items)
				{
					foreach (JsonNode? item in items)
						Add(item, key, value);
				}
			}

			if (message is Hello)
				Add(json, "options", "[]");

			if (json["wonders"] is JsonArray wonders)
			{
				foreach (JsonNode? wonder in wonders)
					Add(wonder, "wonder", ((int)wonder!["improvement"]! - FirstWonder).ToString());
			}

			Add(json["city"], "celebrating", "false");
			return json.ToJsonString();
		}

		/// <summary>The improvements' number of the first wonder, the Pyramids</summary>
		private const int FirstWonder = 25;

		private static void Add(JsonNode? item, string key, string value)
		{
			if (item is JsonObject o && !o.ContainsKey(key))
				o[key] = JsonNode.Parse(value);
		}
	}

	/// <summary>
	/// A program as the bot in the human's seat. It is started with the game and gets the messages on its standard input, a line each;
	/// it answers on its standard output, as OpenCiv2's bots do (docs/BOTS.md there). A bot for one game can thus be started by the other.
	/// </summary>
	public sealed class StdioBot : ISeatBot, IDisposable
	{
		private readonly Process process;
		private bool greeted = false;

		/// <param name="command">The program and its arguments, parted by spaces: python3 mybot.py</param>
		public StdioBot(string command)
		{
			string[] words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);

			if (words.Length == 0)
				throw new ArgumentException("The bot's command is empty");

			this.process = Process.Start(new ProcessStartInfo(words[0], words[1..])
			{
				RedirectStandardInput = true,
				RedirectStandardOutput = true,
				UseShellExecute = false
			}) ?? throw new ArgumentException($"The bot '{command}' did not start");
			Name = command;
		}

		public string Name { get; }

		public void PlayTurn(IGameLink game, Turn turn)
		{
			Greet(game);
			Send(turn);

			while (true)
			{
				BotAction? action = null;

				try
				{
					action = JsonSerializer.Deserialize<BotAction>(Receive(), BotJson.Format);
				}
				catch (JsonException e)
				{
					Send(new { Type = "error", Error = e.Message });
					continue;
				}

				if (action == null)
					continue;

				if (action.Action == "state")
				{
					Turn state = game.State();
					state.Type = "state";
					Send(state);
					continue;
				}

				Result result = game.Act(action);

				// (a unit that is gone is told as null, and other nulls are left out)
				if (action.Unit >= 0 && result.Unit == null)
				{
					JsonObject json = JsonNode.Parse(BotJson.Write(result))!.AsObject();
					json["unit"] = null;
					SendLine(json.ToJsonString());
				}
				else
				{
					Send(result);
				}

				if (action.Action == "end_turn")
					return;
			}
		}

		public int Answer(Question question)
		{
			// (before the first turn the bot does not know the game yet)
			if (!this.greeted)
				return question.Default;

			Send(question);

			try
			{
				JsonNode? answer = JsonNode.Parse(Receive())?["answer"];

				return answer is JsonValue value && value.TryGetValue(out int id) ? id : question.Default;
			}
			catch (Exception e) when (e is JsonException or InvalidOperationException)
			{
				return question.Default;
			}
		}

		public void Tell(Message message)
		{
			if (this.greeted)
				Send(message);
		}

		public void Over(GameOver over)
		{
			if (this.greeted)
			{
				Send(over);
				SendLine("{\"type\":\"end\"}");
			}

			Dispose();
		}

		public void Dispose()
		{
			this.process.StandardInput.Close();

			if (!this.process.WaitForExit(5000))
				this.process.Kill();

			this.process.Dispose();
		}

		private void Greet(IGameLink game)
		{
			if (!this.greeted)
			{
				Send(game.Hello);
				this.greeted = true;
			}
		}

		private void Send(object message) => SendLine(BotJson.Write(message));

		private void SendLine(string line)
		{
			this.process.StandardInput.Write(line + "\n");
			this.process.StandardInput.Flush();
		}

		private string Receive() => this.process.StandardOutput.ReadLine() ?? throw new IOException($"The bot '{Name}' has ended in the middle of the game");
	}

	/// <summary>The other end: plays one of this program's bots over standard input and output, for a game that starts it as a program.</summary>
	public sealed class StdioClient(ISeatBot bot, TextReader input, TextWriter output) : IGameLink
	{
		public Hello Hello { get; private set; } = new();

		public void Run()
		{
			while (input.ReadLine() is string line)
			{
				JsonNode message = JsonNode.Parse(line)!;

				if ((string?)message["type"] == "end")
					return;

				if ((string?)message["type"] == "turn")
				{
					bot.PlayTurn(this, message.Deserialize<Turn>(BotJson.Format)!);
					Act(new BotAction { Action = "end_turn" });
				}
				else
				{
					Handle(message);
				}
			}
		}

		public Turn State() => Request(new BotAction { Action = "state" }, "state").Deserialize<Turn>(BotJson.Format)!;

		public Result Act(BotAction action) => Request(action, "result").Deserialize<Result>(BotJson.Format)!;

		private JsonNode Request(BotAction action, string answer)
		{
			Send(JsonSerializer.Serialize(action, BotJson.Format));

			while (input.ReadLine() is string line)
			{
				JsonNode message = JsonNode.Parse(line)!;

				if ((string?)message["type"] == answer)
					return message;

				Handle(message);
			}

			throw new IOException("The game has gone");
		}

		private void Handle(JsonNode message)
		{
			switch ((string?)message["type"])
			{
				case "hello": Hello = message.Deserialize<Hello>(BotJson.Format)!; break;
				case "question": Send($"{{\"answer\":{bot.Answer(message.Deserialize<Question>(BotJson.Format)!)}}}"); break;
				case "message": bot.Tell(message.Deserialize<Message>(BotJson.Format)!); break;
				case "game_over": bot.Over(message.Deserialize<GameOver>(BotJson.Format)!); break;
			}
		}

		private void Send(string line)
		{
			output.Write(line + "\n");
			output.Flush();
		}
	}
}
