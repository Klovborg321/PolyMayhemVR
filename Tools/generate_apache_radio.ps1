Add-Type -AssemblyName System.Speech
$out = Join-Path $PSScriptRoot "..\Assets\MayhemVR\Resources\ApacheAudio"
New-Item -ItemType Directory -Force -Path $out | Out-Null
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voices = $synth.GetInstalledVoices() | ForEach-Object { $_.VoiceInfo.Name }
$command = if ($voices -contains "Microsoft Hazel Desktop") { "Microsoft Hazel Desktop" } else { $voices[0] }
$pilot = if ($voices -contains "Microsoft Zira Desktop") { "Microsoft Zira Desktop" } else { $command }

$lines = @(
  @{ file="briefing_coral"; voice=$command; rate=-1;
     text="Apache One-One, this is Overlord. Your target is a fuel depot on Coral Reach, a fortified atoll ringed by limestone ridges. The only clean way in is the southern pass, and their guard towers have it zeroed. Take out the ridge towers, then hit the fuel silos in the revetments. Watch the gun emplacements around the airstrip. Good hunting." },
  @{ file="briefing_obsidian"; voice=$command; rate=-1;
     text="Apache One-One, Overlord. Obsidian Forge is a basalt fortress built over an active vent field. Ash will cut visibility and their gunners know the approach. The pass is narrow. Drop the ridge towers first, then work the revetments and burn every silo. Keep clear of the lava glow on the north ridge. You are cleared hot." },
  @{ file="briefing_whiteout"; voice=$command; rate=-1;
     text="Apache One-One, Overlord. Whiteout Fjord is a cold-weather fuel depot cut into a glacial pass. Snow is falling and the ridge towers are dug in above the approach. Their anti-air batteries are radar-guided, so use the terrain and hit the towers before you commit to the base. Five silos are under camo nets. Bring them down and get home." },
  @{ file="briefing_dune"; voice=$command; rate=-1;
     text="Apache One-One, Overlord. Dune Citadel is a desert fuel depot built into a red mesa. The canyon pass is wide but exposed, and they have five ridge towers watching every metre. Anti-aircraft batteries are dug into the base perimeter. Clear the towers, use the dust for cover, and put rockets into the revetments. Five silos. No mistakes." },
  @{ file="briefing_emerald"; voice=$command; rate=-1;
     text="Apache One-One, Overlord. Emerald Veil is a jungle fuel complex hidden under the canopy. Monsoon rain will mask your run, but it will also mask their guns. Six silos are dispersed through the base. Five ridge towers and a heavy anti-aircraft net covers the only pass. This is the deepest strike we have asked of you. Clear the ridge, find every silo, and bring the aircraft home." },
  @{ file="menu_intro"; voice=$command; rate=-1;
     text="Apache Strike. Choose your area of operations, review the briefing, and launch when ready. Good hunting." },
  @{ file="intro"; voice=$command; rate=-1;
     text="Overlord to Apache One-One. Cleared for takeoff. Proceed to the objective and watch the ridge." },
  @{ file="approach"; voice=$command; rate=-1;
     text="Overlord: approaching the island. Expect flak from the ridge towers." },
  @{ file="tower_down"; voice=$command; rate=-1;
     text="Overlord: good hit. Ridge tower down." },
  @{ file="ridge_clear"; voice=$command; rate=-1;
     text="Overlord: ridge defenses suppressed. The pass is clear. Go get those silos." },
  @{ file="silo_down"; voice=$command; rate=-1;
     text="Overlord: direct hit. Fuel storage is burning." },
  @{ file="all_silos"; voice=$command; rate=-1;
     text="Overlord: all fuel silos destroyed. Outstanding. Return to base." },
  @{ file="radar_down"; voice=$command; rate=-1;
     text="Overlord: enemy radar destroyed. Their gunners are blind." },
  @{ file="damage"; voice=$pilot; rate=0;
     text="Apache One-One, taking hits! Break contact and recover!" },
  @{ file="complete"; voice=$command; rate=-1;
     text="Overlord: Apache One-One, mission accomplished. Welcome home." },
  @{ file="failed"; voice=$pilot; rate=0;
     text="Apache One-One is going down. Mayday, mayday." }
)

foreach ($line in $lines) {
  $synth.SelectVoice($line.voice)
  $synth.Rate = $line.rate
  $synth.Volume = 100
  $path = Join-Path $out ($line.file + ".wav")
  $synth.SetOutputToWaveFile($path, $format)
  $synth.Speak($line.text)
  $synth.SetOutputToNull()
  Write-Output ("wrote " + $line.file)
}
$synth.Dispose()
