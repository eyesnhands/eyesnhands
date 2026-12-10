# Makes the sample for build check C-13 (and C-17): a made-up call between two people, spoken by two of
# Windows' own voices — never anyone's real calls (03 §12). Two sound files, one per side of the call,
# and the script of who said what and when:
#
#   powershell -ExecutionPolicy Bypass -File tools\ears-check\make-conversation.ps1 -Out C:\tmp\ears-check -Minutes 30
#
#   them.wav     the other side of the call (as an app's sound)        16 kHz, mono, 16-bit
#   me.wav       the owner (as the microphone)                         16 kHz, mono, 16-bit
#   script.json  [{ "who": "them"|"me", "start": s, "end": s, "text": "..." }]
#
# About one turn in eight starts before the other person has finished: two people talking at once.
param(
  [string]$Out = (Join-Path $PSScriptRoot 'sample'),
  [int]$Minutes = 30,
  [int]$Seed = 7,
  [string]$ThemVoice = 'Microsoft David Desktop',
  [string]$MeVoice = 'Microsoft Zira Desktop'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force $Out | Out-Null
$rate = 16000
$rnd = New-Object System.Random $Seed
function Pick($list) { $list[$rnd.Next($list.Count)] }

$names = 'Sarah', 'Tom', 'Priya', 'Marcus', 'Helen', 'James', 'Fatima', 'Oliver', 'Grace', 'Daniel', 'Aisha', 'Robert'
$companies = 'Northwind', 'Bluebell Logistics', 'Harbour Print', 'Greenfield Builders', 'Apex Supplies', 'Riverside Dental', 'Oakwood Joinery'
$items = 'the invoice', 'the delivery note', 'the quote', 'the purchase order', 'the contract', 'the timesheet', 'the price list', 'the stock report', 'the booking form', 'the insurance certificate'
$days = 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'
$times = 'in the morning', 'after lunch', 'by the end of the day', 'first thing tomorrow', 'later this afternoon', 'before the weekend'
$things = 'the boiler', 'the new kitchen units', 'the printer paper', 'the replacement parts', 'the samples', 'the brochures', 'the flooring', 'the cleaning supplies'

$themSay = @(
  { "Hi, it's $(Pick $names) from $(Pick $companies). I'm calling about $(Pick $items)." },
  { "Could you send me $(Pick $items) for last month? Our accounts team are asking for it." },
  { "We still haven't received $(Pick $items). Can you check on it for me?" },
  { "The delivery of $(Pick $things) is booked for $(Pick $days) $(Pick $times). Is that still all right for you?" },
  { "I spoke to $(Pick $names) yesterday and they said it would be sorted by $(Pick $days)." },
  { "Can you remind me what we agreed about $(Pick $items)? I can't find the email." },
  { "We'd like to move the meeting to $(Pick $days) $(Pick $times), if that works on your side." },
  { "The total looks higher than we expected. Can you explain the difference?" },
  { "Our driver couldn't get into the yard, so $(Pick $things) went back to the depot." },
  { "If you can confirm today, we can get $(Pick $things) out to you on $(Pick $days)." },
  { "That's great, thank you. I'll let $(Pick $names) know." },
  { "Is it best to call you on this number, or should I ask for $(Pick $names)?" }
)
$meSay = @(
  { "Yes, I can do that. I'll send $(Pick $items) $(Pick $times)." },
  { "Let me check with $(Pick $names) and come back to you." },
  { "I've got $(Pick $items) here. It went out on $(Pick $days)." },
  { "That should be fine. I'll put it in the diary for $(Pick $days)." },
  { "Sorry about the delay. We had a problem with the courier last week." },
  { "Can you email me the details, so I have it in writing?" },
  { "I'll ask the accounts team to look at it today." },
  { "Thanks, that's really helpful. Is there anything else you need from me?" },
  { "We ordered $(Pick $things) from $(Pick $companies), but they haven't arrived yet." },
  { "I think $(Pick $names) has the signed copy. I'll forward it to you." },
  { "Can we keep $(Pick $days) $(Pick $times)? Anything later is difficult for us." },
  { "No problem at all. Speak to you soon." }
)

$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo($rate, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
function Speak($voice, $text) {
  $synth.SelectVoice($voice)
  $ms = New-Object System.IO.MemoryStream
  $synth.SetOutputToAudioStream($ms, $fmt)
  $synth.Speak($text)
  $synth.SetOutputToNull()
  $bytes = $ms.ToArray()
  $samples = New-Object Int16[] ([int]($bytes.Length / 2))
  [Buffer]::BlockCopy($bytes, 0, $samples, 0, $samples.Length * 2)
  return ,$samples
}

$total = $Minutes * 60 * $rate
$tracks = @{ them = (New-Object Int16[] $total); me = (New-Object Int16[] $total) }
$script = New-Object System.Collections.Generic.List[object]
$t = [int](0.8 * $rate)
$who = 'them'
$lastEnd = 0
while ($true) {
  $pool = if ($who -eq 'them') { $themSay } else { $meSay }
  $text = (1..(1 + $rnd.Next(2)) | ForEach-Object { & (Pick $pool) }) -join ' '
  $voice = if ($who -eq 'them') { $ThemVoice } else { $MeVoice }
  $samples = Speak $voice $text
  if ($t + $samples.Length -ge $total) { break }
  [Array]::Copy($samples, 0, $tracks[$who], $t, $samples.Length)
  $end = $t + $samples.Length
  $script.Add([ordered]@{ who = $who; start = [math]::Round($t / $rate, 2); end = [math]::Round($end / $rate, 2); text = $text })
  $lastEnd = $end
  $who = if ($who -eq 'them') { 'me' } else { 'them' }
  # The next turn: after a short pause, or (one in eight) before this one has finished.
  if ($rnd.Next(8) -eq 0) { $t = $end - [int]((0.5 + $rnd.NextDouble()) * $rate) }
  else { $t = $end + [int]((0.4 + $rnd.NextDouble() * 1.1) * $rate) }
}
$synth.Dispose()

function Write-Wav($file, [Int16[]]$samples) {
  $fs = [IO.File]::Create($file)
  $w = New-Object IO.BinaryWriter $fs
  $data = $samples.Length * 2
  $w.Write([Text.Encoding]::ASCII.GetBytes('RIFF')); $w.Write([int](36 + $data)); $w.Write([Text.Encoding]::ASCII.GetBytes('WAVE'))
  $w.Write([Text.Encoding]::ASCII.GetBytes('fmt ')); $w.Write([int]16); $w.Write([int16]1); $w.Write([int16]1)
  $w.Write([int]$rate); $w.Write([int]($rate * 2)); $w.Write([int16]2); $w.Write([int16]16)
  $w.Write([Text.Encoding]::ASCII.GetBytes('data')); $w.Write([int]$data)
  $bytes = New-Object byte[] $data
  [Buffer]::BlockCopy($samples, 0, $bytes, 0, $data)
  $w.Write($bytes)
  $w.Close()
}
$length = [int]($lastEnd + 2 * $rate)
foreach ($k in 'them', 'me') {
  $trimmed = New-Object Int16[] $length
  [Array]::Copy($tracks[$k], $trimmed, $length)
  Write-Wav (Join-Path $Out "$k.wav") $trimmed
}
$script | ConvertTo-Json -Depth 3 | Set-Content -Encoding UTF8 (Join-Path $Out 'script.json')
$words = ($script | ForEach-Object { ($_.text -split '\s+').Count } | Measure-Object -Sum).Sum
Write-Output ("Made {0}: {1} turns, {2} words, {3:N1} minutes" -f $Out, $script.Count, $words, ($length / $rate / 60))
