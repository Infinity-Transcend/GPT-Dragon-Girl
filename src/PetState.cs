using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace Lunaria
{
    public class PetTask
    {
        public int Id;
        public string Text;
        public bool Done;
        public long AddedUtc, MentionedUtc;
        public bool SkipReminders;
    }

    public partial class PetState
    {
        public bool NightMode;
        public double Scale = 1, Left = double.NaN, Top = double.NaN;
        public bool AlwaysOnTop = true, Roam, Quiet, PassThrough, ReducedMotion, Sleeping;
        public bool DeskAwareness = true;
        public int Bond = 12, Energy = 85, Fullness = 75, FocusCount, FocusMinutes;
        public int FocusLength, PausedSeconds, ReminderMinutes, HighScore;
        public long FocusEndUtc, ReminderUtc, CareUtc = DateTime.UtcNow.Ticks;
        public string Note = "", Provider = "local", OpenAIModel = "gpt-4.1-mini", OllamaModel = "qwen3:4b";
        public string LinkedThread = "", QueuedMessage = "", QueuedText = "", QueuedClient = "", LastUserBeforeSend = "";
        public long SentUtc;
        public List<PetTask> Tasks = new List<PetTask>();
        public List<string> Postcards = new List<string>();

        public static int Meter(int n) { return Math.Max(0, Math.Min(100, n)); }

        internal void Normalize()
        {
            CharacterName = ValidName(CharacterName) ?? DefaultName;
            InstantPairingName = ValidName(InstantPairingName) ?? DefaultName;
            NormalizePlanner();
            NormalizeWeather();
            NormalizeMusic();
            NormalizeGestureHistory();
            NormalizePastimes();
            NormalizeEchoes();
            if (RoamFrequency<0 || RoamFrequency>2) RoamFrequency=1;
            Scale = double.IsNaN(Scale) || double.IsInfinity(Scale) ? 1 : Math.Max(0.5, Math.Min(2,Scale));
            Bond = Meter(Bond); Energy = Meter(Energy); Fullness = Meter(Fullness);
            if (Tasks == null) Tasks = new List<PetTask>();
            if (Postcards == null) Postcards = new List<string>();
            var uniqueCards = new HashSet<string>();
            Postcards.RemoveAll(key => !TravelRoute.HasPostcard(key) || !uniqueCards.Add(key));
            Tasks.RemoveAll(t => t == null || string.IsNullOrWhiteSpace(t.Text));
            NormalizeJournalReminders();
            if (CareUtc <= 0 || CareUtc > DateTime.UtcNow.Ticks) CareUtc = DateTime.UtcNow.Ticks;
            Guid linked;
            ChatGptUrl = Companion.NormalizeChatGptUrl(ChatGptUrl) ?? "";
            if (!NativeInstantChatBridge.IsPairingCode(InstantPairingCode)) InstantPairingCode="";
            if (Provider != "openai" && Provider != "ollama" && !(Provider == "instant" && InstantPairingCode.Length != 0) && !(Provider == "chatgpt" && ChatGptUrl.Length != 0) &&
                !(Provider == "codex" && Guid.TryParseExact(LinkedThread, "D", out linked))) Provider = "local";
            if (FocusLength < 1 || FocusLength > 180) { FocusEndUtc = 0; PausedSeconds = 0; FocusLength = 0; }
            if (ReminderMinutes < 1 || ReminderMinutes > 240) ReminderMinutes = 0;
        }

        internal bool UpdateCare(long now)
        {
            // Count complete ten-minute intervals. A long absence costs at most three intervals.
            int periods = (int)Math.Min(3, Math.Max(0, now - CareUtc) / TimeSpan.FromMinutes(10).Ticks);
            if (periods == 0) return false;
            CareUtc = now;
            Fullness = Meter(Fullness - periods);
            Energy = Meter(Energy + periods * (Sleeping ? 8 : -1));
            return true;
        }
    }

    internal class StateStore
    {
        readonly string path;
        readonly XmlSerializer xml = new XmlSerializer(typeof(PetState));
        public StateStore(string directory) { path = Path.Combine(directory, "companion.xml"); }

        public PetState Load()
        {
            foreach (string file in new[] { path, path + ".bak" })
            {
                if (!File.Exists(file)) continue;
                try
                {
                    using (var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 8000000 }))
                    {
                        var state = (PetState)xml.Deserialize(reader);
                        state.Normalize();
                        return state;
                    }
                }
                catch (InvalidOperationException) { }
                catch (XmlException) { }
                catch (IOException) { }
            }
            return new PetState();
        }

        public void Save(PetState state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = XmlWriter.Create(file, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize, Indent = true }))
                    xml.Serialize(writer, state);
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak", true);
            else File.Move(temp, path);
        }
    }
}
