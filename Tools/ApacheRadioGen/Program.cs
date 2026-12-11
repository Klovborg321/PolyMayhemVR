using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

// Generates the Apache Strike radio WAVs with a male OneCore voice (Microsoft George).
// Run from the Unity project folder: dotnet run --project Tools/ApacheRadioGen
// Each line is spoken from SSML (pauses, deeper pitch, urgency), then pushed through a radio chain:
// trimmed, normalised, driven into soft saturation and framed by a squelch burst and tail.
class Program
{
    // Ssml is the inner text; Rate and Pitch are SSML prosody values; Drive is how hard the radio saturates.
    sealed record Line(string File, string Ssml, string Rate, string Pitch, float Drive);

    // Briefings keep the exact words shown on the mission board; only pauses are added.
    static string Brief(string text) => text.Replace(". ", ". <break time='380ms'/> ").Replace(", ", ", <break time='120ms'/> ");

    static readonly Line[] Lines =
    {
        new("briefing_coral", Brief("Firestorm One, this is Overlord. Your target is a fuel depot on Coral Reach, a fortified atoll ringed by limestone ridges. The only clean way in is the southern pass, and their guard towers have it zeroed. Take out the ridge towers, then hit the fuel silos in the revetments. Watch the gun emplacements around the airstrip. Good hunting."), "-6%", "-12%", 1.35f),
        new("briefing_obsidian", Brief("Firestorm One, this is Overlord. Obsidian Forge is a basalt fortress built over an active vent field. Ash will cut visibility and their gunners know the approach. The pass is narrow. Drop the ridge towers first, then work the revetments and burn every silo. Keep clear of the lava glow on the north ridge. You are cleared hot."), "-6%", "-12%", 1.35f),
        new("briefing_whiteout", Brief("Firestorm One, this is Overlord. Whiteout Fjord is a cold-weather fuel depot cut into a glacial pass. Snow is falling and the ridge towers are dug in above the approach. Their anti-air batteries are radar-guided, so use the terrain and hit the towers before you commit to the base. Five silos are under camo nets. Bring them down and get home."), "-6%", "-12%", 1.35f),
        new("briefing_dune", Brief("Firestorm One, this is Overlord. Dune Citadel is a desert fuel depot built into a red mesa. The canyon pass is wide but exposed, and they have five ridge towers watching every metre. AA batteries are dug into the base perimeter. Clear the towers, use the dust for cover, and put rockets into the revetments. Five silos. No mistakes."), "-6%", "-12%", 1.35f),
        new("briefing_emerald", Brief("Firestorm One, this is Overlord. Emerald Veil is a jungle fuel complex hidden under the canopy. Monsoon rain will mask your run, but it will also mask their guns. Six silos are dispersed through the base. Five ridge towers and a heavy AA net cover the only pass. This is the deepest strike we have asked of you. Clear the ridge, find every silo, and bring the aircraft home."), "-6%", "-12%", 1.35f),
        new("menu_intro", "Apache Strike. <break time='450ms'/> This is Overlord. <break time='350ms'/> Choose your area of operations. <break time='250ms'/> Study the briefing. <break time='250ms'/> And once you launch, <break time='150ms'/> you do not come home <break time='150ms'/> until the job is done. <break time='450ms'/> Good hunting.", "-4%", "-12%", 1.5f),
        new("intro", "Firestorm One, this is Overlord. <break time='300ms'/> Hello, Firestorm One. <break time='250ms'/> You have a green light. <break time='300ms'/> <prosody rate='+22%' volume='x-loud'>Go! Go! Go!</prosody> <break time='350ms'/> Stay low, hit the objective, and watch that ridge!", "+4%", "-8%", 2.2f),
        new("approach", "Firestorm One, you are approaching the island. <break time='250ms'/> Heads up! <break time='150ms'/> Expect heavy flak from the ridge towers!", "+8%", "-6%", 2.2f),
        new("tower_down", "Good hit, Firestorm One! <break time='200ms'/> Ridge tower is down!", "+10%", "-4%", 2.4f),
        new("ridge_clear", "Ridge defences suppressed! <break time='250ms'/> The pass is clear! <break time='250ms'/> Now go get those silos!", "+8%", "-6%", 2.4f),
        new("silo_down", "Direct hit! <break time='200ms'/> Fuel storage is burning!", "+10%", "-4%", 2.4f),
        new("all_silos", "That was the last one! <break time='200ms'/> All fuel silos destroyed! <break time='300ms'/> Outstanding work, Firestorm One. <break time='250ms'/> Now get out of there. <break time='150ms'/> Return to base!", "+6%", "-6%", 2.2f),
        new("radar_down", "Enemy radar destroyed! <break time='250ms'/> Their gunners are blind! <break time='200ms'/> Nice work, Firestorm One!", "+8%", "-6%", 2.2f),
        new("damage", "Firestorm One, you are taking hits! <break time='150ms'/> Break contact! <break time='120ms'/> Break contact and recover!", "+18%", "+2%", 2.8f),
        new("complete", "Firestorm One, <break time='250ms'/> mission accomplished. <break time='450ms'/> That base is burning behind you. <break time='350ms'/> Welcome home.", "-8%", "-12%", 1.6f),
        new("failed", "Firestorm One is going down! <break time='150ms'/> Mayday! Mayday! <break time='200ms'/> We are going in hard!", "+16%", "+4%", 2.8f),
    };

    static async Task<int> Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : Path.Combine("Assets", "MayhemVR", "Resources", "ApacheAudio");
        Directory.CreateDirectory(outDir);

        using var synth = new SpeechSynthesizer();
        var voice = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.DisplayName.Contains("George"))
                    ?? SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Gender == VoiceGender.Male);
        if (voice == null)
        {
            Console.Error.WriteLine("No male speech voice is installed.");
            return 1;
        }
        synth.Voice = voice;
        Console.WriteLine("Voice: " + voice.DisplayName + " (" + voice.Gender + ", " + voice.Language + ")");

        foreach (var line in Lines)
        {
            string ssml = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='" + voice.Language + "'>"
                        + "<prosody rate='" + line.Rate + "' pitch='" + line.Pitch + "' volume='x-loud'>" + line.Ssml + "</prosody></speak>";
            using var stream = await synth.SynthesizeSsmlToStreamAsync(ssml);
            byte[] bytes;
            using (var reader = new DataReader(stream.GetInputStreamAt(0)))
            {
                await reader.LoadAsync((uint)stream.Size);
                bytes = new byte[stream.Size];
                reader.ReadBytes(bytes);
            }
            var path = Path.Combine(outDir, line.File + ".wav");
            float seconds = Radio(bytes, path, line.Drive, line.File.GetHashCode());
            Console.WriteLine("wrote " + line.File + ".wav (" + seconds.ToString("0.0") + " s)");
        }
        return 0;
    }

    // Reads the synthesizer's 16-bit PCM WAV, applies the radio chain and writes a mono 16-bit WAV.
    static float Radio(byte[] wav, string path, float drive, int seed)
    {
        int rate = BitConverter.ToInt32(wav, 24);
        int channels = BitConverter.ToInt16(wav, 22);
        int pos = 12, dataStart = -1, dataLength = 0;
        while (pos + 8 <= wav.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(wav, pos, 4);
            int size = BitConverter.ToInt32(wav, pos + 4);
            if (id == "data") { dataStart = pos + 8; dataLength = Math.Min(size, wav.Length - dataStart); break; }
            pos += 8 + size + (size & 1);
        }
        if (dataStart < 0) throw new InvalidDataException("no data chunk");
        int frames = dataLength / (2 * channels);
        var x = new float[frames];
        for (int i = 0; i < frames; i++) x[i] = BitConverter.ToInt16(wav, dataStart + i * 2 * channels) / 32768f;

        // Trim silence so each call starts the instant the squelch opens.
        int first = 0, last = frames - 1;
        while (first < frames && Math.Abs(x[first]) < 0.01f) first++;
        while (last > first && Math.Abs(x[last]) < 0.01f) last--;
        first = Math.Max(0, first - rate / 50); last = Math.Min(frames - 1, last + rate / 20);
        float peak = 0.0001f;
        for (int i = first; i <= last; i++) peak = Math.Max(peak, Math.Abs(x[i]));

        var rng = new Random(seed);
        int open = rate * 9 / 100, tail = rate * 22 / 100;
        var output = new System.Collections.Generic.List<float>(open + (last - first) + tail);
        float hiss = 0f;
        float Noise() { hiss = hiss * 0.55f + ((float)rng.NextDouble() * 2f - 1f) * 0.45f; return hiss; }
        // Squelch open: a click and a short burst of static.
        for (int i = 0; i < open; i++) { float t = i / (float)open; output.Add((i < rate / 400 ? 0.7f : 0f) + Noise() * 0.32f * (1f - t)); }
        float norm = 0.95f / peak, shape = (float)Math.Tanh(drive);
        // The voice pads every sentence with its own long pause; cap each gap so the call keeps its pace.
        int maxGap = (int)(rate * (drive < 1.7f ? 0.5f : 0.26f)), quiet = 0;
        for (int i = first; i <= last; i++)
        {
            quiet = Math.Abs(x[i]) < 0.012f ? quiet + 1 : 0;
            if (quiet > maxGap) continue;
            float v = (float)Math.Tanh(x[i] * norm * drive) / shape;
            output.Add(v * 0.9f + Noise() * 0.018f);
        }
        // Squelch tail: the static burst you hear when the transmitter keys off.
        for (int i = 0; i < tail; i++) { float t = i / (float)tail; output.Add(Noise() * 0.38f * (t < 0.12f ? t / 0.12f : 1f - (t - 0.12f) / 0.88f)); }

        using (var file = new BinaryWriter(File.Create(path)))
        {
            int bytes = output.Count * 2;
            file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); file.Write(36 + bytes);
            file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(rate); file.Write(rate * 2); file.Write((short)2); file.Write((short)16);
            file.Write(System.Text.Encoding.ASCII.GetBytes("data")); file.Write(bytes);
            foreach (float v in output) file.Write((short)Math.Round(Math.Clamp(v, -1f, 1f) * 32767f));
        }
        return output.Count / (float)rate;
    }
}
