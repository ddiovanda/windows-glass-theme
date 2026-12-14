using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GlassSuite
{
    public class LiveMediaState
    {
        public bool HasSession { get; set; }
        public string Title { get; set; } = "Midnight Glass";
        public string Artist { get; set; } = "Windows Media Session";
        public bool IsPlaying { get; set; }
        public string ThumbnailPath { get; set; } = "";
    }

    /// <summary>
    /// 100% offline Windows 11 SMTC (System Media Transport Controls) bridge.
    /// Uses a single lightweight hidden built-in Windows PowerShell 5.1 WinRT reader (0 NuGet, 0 internet, 0 third-party).
    /// Streams live Title, Artist, Playing/Paused status, and real Album Art PNG!
    /// </summary>
    public class MediaSessionService : IDisposable
    {
        private Process _proc;
        private CancellationTokenSource _cts;
        public event Action<LiveMediaState> MediaUpdated;

        private static readonly string ThumbPath = Path.Combine(Path.GetTempPath(), "glass-suite-smtc-thumb.png");

        public void Start()
        {
            _cts = new CancellationTokenSource();
            Task.Run(() => RunBridgeLoop(_cts.Token));
        }

        private void RunBridgeLoop(CancellationToken ct)
        {
            string thumbEsc = ThumbPath.Replace("'", "''");
            string script = $@"
$OutputEncoding = [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTaskGen = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {{ $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' }})[0]
function Await($op, $t) {{
    $m = $asTaskGen.MakeGenericMethod($t)
    $net = $m.Invoke($null, @($op))
    $net.Wait(-1) | Out-Null
    return $net.Result
}}
[Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager,Windows.Media.Control,ContentType=WindowsRuntime] | Out-Null
[Windows.Storage.Streams.DataReader,Windows.Storage.Streams,ContentType=WindowsRuntime] | Out-Null
$mgr = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
$lastKey = ''
$lastThumbTitle = ''
while ($true) {{
    try {{
        $sess = $mgr.GetCurrentSession()
        if ($sess -ne $null) {{
            $props = Await ($sess.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
            $pb = $sess.GetPlaybackInfo()
            $title = ($props.Title -replace '[\r\n\t]+', ' ').Trim()
            $artist = ($props.Artist -replace '[\r\n\t]+', ' ').Trim()
            $st = if ($pb.PlaybackStatus.ToString() -eq 'Playing') {{ '1' }} else {{ '0' }}
            $hasThumb = '0'
            if ($props.Thumbnail -ne $null) {{
                if ($title -ne $lastThumbTitle -or -not (Test-Path '{thumbEsc}')) {{
                    try {{
                        $stream = Await ($props.Thumbnail.OpenReadAsync()) ([Windows.Storage.Streams.IRandomAccessStreamWithContentType])
                        $sz = [uint32]$stream.Size
                        if ($sz -gt 0 -and $sz -lt 5000000) {{
                            $reader = New-Object Windows.Storage.Streams.DataReader($stream.GetInputStreamAt(0))
                            Await ($reader.LoadAsync($sz)) ([uint32]) | Out-Null
                            $buf = New-Object byte[] $sz
                            $reader.ReadBytes($buf)
                            [System.IO.File]::WriteAllBytes('{thumbEsc}', $buf)
                            $reader.Dispose()
                            $lastThumbTitle = $title
                        }}
                        $stream.Dispose()
                    }} catch {{}}
                }}
                if (Test-Path '{thumbEsc}') {{ $hasThumb = '1' }}
            }}
            $key = ""1`t$title`t$artist`t$st`t$hasThumb""
        }} else {{
            $key = ""0`t`t`t0`t0""
        }}
        if ($key -ne $lastKey) {{
            $lastKey = $key
            [Console]::WriteLine($key)
            [Console]::Out.Flush()
        }}
    }} catch {{}}
    Start-Sleep -Milliseconds 1500
}}
";
            try
            {
                string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {enc}")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                _proc = Process.Start(psi);
                if (_proc == null) return;

                while (!ct.IsCancellationRequested && !_proc.HasExited)
                {
                    string line = _proc.StandardOutput.ReadLine();
                    if (line == null) break;
                    var parts = line.Split('\t');
                    if (parts.Length >= 5)
                    {
                        bool has = parts[0] == "1";
                        var state = new LiveMediaState
                        {
                            HasSession = has,
                            Title = has && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : "Midnight Glass",
                            Artist = has && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2] : (has ? "Windows Media Session" : "Windows Media Session · Ready"),
                            IsPlaying = has && parts[3] == "1",
                            ThumbnailPath = (has && parts[4] == "1" && File.Exists(ThumbPath)) ? ThumbPath : ""
                        };
                        MediaUpdated?.Invoke(state);
                    }
                }
            }
            catch { }
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch { }
            try { if (_proc != null && !_proc.HasExited) _proc.Kill(); } catch { }
            try { _proc?.Dispose(); } catch { }
        }
    }
}
