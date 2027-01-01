using System;
using System.Linq;
using System.Net.Http;
using System.Speech.Recognition;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public sealed class VoiceOrders : IDisposable
{
	public static readonly string[] Phrases = new string[113]
	{
		"follow me", "come here", "come to me", "on me", "with me", "regroup", "group up", "stick with me", "fall back", "back up",
		"retreat", "rotate", "help me", "stay here", "wait here", "hold here", "hold this position", "stop moving", "stand still", "guard this",
		"camp here", "push", "push them", "attack", "rush them", "go in", "kill them", "shoot them", "fight them", "third party them",
		"revive me", "pick me up", "get me up", "i'm down", "i'm knocked", "help me up", "give me meds", "give me heals", "give me shields", "i need heals",
		"i need shields", "i need meds", "drop me heals", "drop me shields", "give me a med kit", "give me a gun", "give me a weapon", "i need a gun", "drop me a gun", "give me ammo",
		"i need ammo", "give me mats", "i need mats", "drop mats", "give me wood", "give me materials", "heal up", "drink up", "shield up", "pop a mini",
		"loot up", "go loot", "find a chest", "open the chest", "get some mats", "gear up", "build a box", "box up", "box me up", "cover me",
		"protect me", "build a wall", "build cover", "ramp up", "high ground", "build a ramp", "build a tower", "crank nineties", "do your own thing", "free roam",
		"never mind", "stop following me", "go to tilted", "go to pleasant", "go to retail", "go to salty", "go to greasy", "go to dusty", "go to loot lake", "go to lazy",
		"go to lonely", "go to fatal", "go to haunted", "go to junk", "go to risky", "go to wailing", "go to paradise", "go to frosty", "go to polar", "go to happy",
		"go to misty", "go to sweaty sands", "go to holly", "go to steamy", "go to slurpy", "go to weeping", "go to craggy", "go to frenzy", "go to dirty", "go to the agency",
		"go to the yacht", "go to the grotto", "go to the shark"
	};

	private const float Sure = 0.74f;

	private const float SureOfAWord = 0.86f;

	private readonly HttpClient _http = BackendHost.LocalClient(5);

	private readonly string _player;

	private readonly Action<string> _heard;

	private SpeechRecognitionEngine? _engine;

	private DateTime _last = DateTime.MinValue;

	private VoiceOrders(string player, Action<string> heard)
	{
		_player = player;
		_heard = heard;
	}

	public static VoiceOrders? Start(string player, Action<string> heard, out string? problem)
	{
		problem = null;
		VoiceOrders voiceOrders = new VoiceOrders(player, heard);
		try
		{
			RecognizerInfo recognizerInfo = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault((RecognizerInfo r) => r.Culture.TwoLetterISOLanguageName == "en");
			if (recognizerInfo == null)
			{
				problem = "Windows has no English speech recognition on this PC. Add it in Windows Settings > Time & language > Speech.";
				return null;
			}
			SpeechRecognitionEngine? speechRecognitionEngine = (voiceOrders._engine = new SpeechRecognitionEngine(recognizerInfo));
			GrammarBuilder grammarBuilder = new GrammarBuilder
			{
				Culture = recognizerInfo.Culture
			};
			grammarBuilder.Append(new Choices(Phrases));
			speechRecognitionEngine.LoadGrammar(new Grammar(grammarBuilder));
			speechRecognitionEngine.SpeechRecognized += voiceOrders.OnRecognized;
			speechRecognitionEngine.SetInputToDefaultAudioDevice();
			speechRecognitionEngine.RecognizeAsync(RecognizeMode.Multiple);
			Log.Write("voice orders: listening (on this PC only, nothing is recorded)");
			return voiceOrders;
		}
		catch (Exception ex)
		{
			Log.Write("voice orders: " + ex.GetType().Name + ": " + ex.Message);
			problem = "No microphone to listen to. Plug one in, or allow it in Windows Settings > Privacy & security > Microphone.";
			voiceOrders.Dispose();
			return null;
		}
	}

	private void OnRecognized(object? sender, SpeechRecognizedEventArgs e)
	{
		string text = e.Result.Text;
		if (!(e.Result.Confidence < (text.Contains(' ') ? 0.74f : 0.86f)) && !((DateTime.UtcNow - _last).TotalMilliseconds < 700.0))
		{
			_last = DateTime.UtcNow;
			SendAsync(text);
		}
	}

	private async Task SendAsync(string text)
	{
		try
		{
			JsonObject jsonObject = new JsonObject
			{
				["name"] = _player,
				["text"] = text
			};
			using HttpResponseMessage httpResponseMessage = await _http.PostAsync($"http://127.0.0.1:{BackendService.Port}/rewyndhq/api/bots/say", new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json"));
			if (httpResponseMessage.IsSuccessStatusCode)
			{
				_heard(text);
			}
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is ObjectDisposedException) ? true : false)
		{
		}
	}

	public void Dispose()
	{
		SpeechRecognitionEngine engine = _engine;
		_engine = null;
		if (engine != null)
		{
			engine.SpeechRecognized -= OnRecognized;
			Task.Run(() =>
			{
				try
				{
					engine.RecognizeAsyncCancel();
					engine.Dispose();
				}
				catch (Exception)
				{
				}
			});
		}
		_http.Dispose();
	}
}
