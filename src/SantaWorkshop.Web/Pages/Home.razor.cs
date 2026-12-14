using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using SantaWorkshop.Shared;
using SantaWorkshop.Simulation;
using SantaWorkshop.Web.Components;

namespace SantaWorkshop.Web.Pages;

public enum PlayerTool
{
    Inspect,
    Cookies,
    Magic,
    Gift,
    Tool,
    Reindeer,
    Wolf,
    Lokatepe,
    Vezero
}

public partial class Home
{
    private const string SaveKey = "santas-workshop-save-v1";
    private const string LanguageKey = "santas-workshop-lang";
    private const int ElfStride = 16;
    private const int MaxToasts = 4;

    private static readonly int[] Speeds = [0, 1, 5, 20, 60];

    private static readonly (PlayerTool Tool, string Icon)[] Tools =
    [
        (PlayerTool.Inspect, "🔍"),
        (PlayerTool.Cookies, "🍪"),
        (PlayerTool.Magic, "✨"),
        (PlayerTool.Gift, "🎁"),
        (PlayerTool.Tool, "🔧"),
        (PlayerTool.Reindeer, "🦌"),
        (PlayerTool.Lokatepe, "🐇"),
        (PlayerTool.Vezero, "🦬"),
        (PlayerTool.Wolf, "🐺")
    ];

    private readonly Dictionary<Guid, (int X, int Y)> _lastPositions = [];
    private readonly Dictionary<Guid, int> _elfIndex = [];
    private readonly List<Toast> _toasts = [];
    private readonly CancellationTokenSource _cts = new();

    private IJSObjectReference? _module;
    private DotNetObjectReference<Home>? _selfReference;
    private ElementReference _canvas;
    private ElementReference _populationChart;
    private ElementReference _languageChart;
    private ElementReference _moodChart;

    private SimulationEngine? _engine;
    private WorldStatistics? _stats;
    private int _speed = 1;
    private int _terrainVersion = -1;
    private PlayerTool _tool = PlayerTool.Inspect;
    private Guid? _selectedElf;
    private string _tab = "chronicle";
    private string? _status;
    private DateTime _statusUntil;
    private bool _confirmNew;
    private bool _chartsDirty = true;
    private int _chartDay = -1;
    private bool _loopStarted;
    private bool _follow;
    private bool _toastsEnabled = true;
    private bool _soundEnabled;
    private bool _showSettings;
    private long _lastVoiceTick;
    private string[] _activityCache = [];
    private long _activityAt;
    private int _nextToastId;

    private sealed record Toast(int Id, WorldEvent Event, DateTime Until);

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    private Elf? SelectedElf => _selectedElf is { } id ? _engine?.World.FindElf(id) : null;

    private string Tab(string name) => _tab == name ? "active" : "";

    protected override async Task OnInitializedAsync()
    {
        _module = await JS.InvokeAsync<IJSObjectReference>("import", "./js/workshop.js");
        var language = await _module.InvokeAsync<string?>("load", LanguageKey);
        Ui.Lang = language == Texts.English ? Texts.English : Texts.Hungarian;

        var json = await _module.InvokeAsync<string?>("load", SaveKey);
        var world = json is null ? null : SaveSerializer.Deserialize(json);
        if (world is not null)
        {
            SetEngine(new SimulationEngine(world));
            ShowStatus(Ui.T("status.welcome", world.Day));
        }
        else
        {
            SetEngine(SimulationEngine.CreateNew(Random.Shared.Next()));
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_module is null || _engine is null)
        {
            return;
        }

        if (!_loopStarted)
        {
            _loopStarted = true;
            _selfReference = DotNetObjectReference.Create(this);
            await _module.InvokeVoidAsync("init", _canvas, _selfReference);
            await PushFrameAsync(1, advanced: false);
            _ = RunLoopAsync(_cts.Token);
        }

        if (_tab == "charts" && _chartsDirty)
        {
            _chartsDirty = false;
            await DrawChartsAsync();
        }
    }

    private void SetEngine(SimulationEngine engine)
    {
        if (_engine is not null)
        {
            _engine.EventLogged -= OnEventLogged;
        }

        _engine = engine;
        _engine.EventLogged += OnEventLogged;
        _speed = 1;
        _terrainVersion = -1;
        _lastPositions.Clear();
        _toasts.Clear();
        _selectedElf = null;
        _follow = false;
        _stats = engine.GetStatistics();
        _chartsDirty = true;
    }

    private void OnEventLogged(WorldEvent entry)
    {
        if (!_toastsEnabled || !Texts.IsEmergent(entry))
        {
            return;
        }

        _toasts.Add(new Toast(_nextToastId++, entry, DateTime.UtcNow.AddSeconds(12)));
        if (_toasts.Count > MaxToasts)
        {
            _toasts.RemoveAt(0);
        }
    }

    private void DismissToast(Toast toast) => _toasts.Remove(toast);

    private void ToggleToasts()
    {
        _toastsEnabled = !_toastsEnabled;
        if (!_toastsEnabled)
        {
            _toasts.Clear();
        }
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        var last = 0.0;
        var accumulator = 0.0;
        var lastUi = 0.0;
        var lastSave = 0.0;
        var lastPush = 0.0;

        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(16, token);
            }
            catch (TaskCanceledException)
            {
                break;
            }

            if (_engine is null)
            {
                continue;
            }

            var now = clock.Elapsed.TotalMilliseconds;
            var elapsed = now - last;
            last = now;
            if (_speed > 0)
            {
                // Cap the backlog so a slow device skips time instead of freezing.
                accumulator = Math.Min(accumulator + elapsed / 1000.0 * _speed, 8);
            }

            var ticks = 0;
            var budget = Stopwatch.StartNew();
            // Short slices keep the browser's single thread free to paint between simulation bursts.
            while (accumulator >= 1 && budget.ElapsedMilliseconds < 10)
            {
                _engine.Tick();
                accumulator -= 1;
                ticks++;
            }

            if (ticks > 0)
            {
                // Interpolate over the real time since the previous frame so motion stays continuous.
                var sincePush = now - lastPush;
                lastPush = now;
                await PushFrameAsync(Math.Clamp(sincePush, 16, 1000), advanced: true);
            }

            if (_engine.World.Day != _chartDay)
            {
                _chartDay = _engine.World.Day;
                _chartsDirty = true;
            }

            if (_status is not null && DateTime.UtcNow > _statusUntil)
            {
                _status = null;
            }

            _toasts.RemoveAll(t => DateTime.UtcNow > t.Until);

            if (now - lastUi > 400)
            {
                lastUi = now;
                _stats = _engine.GetStatistics();
                StateHasChanged();
            }

            if (now - lastSave > 30_000)
            {
                lastSave = now;
                await SaveAsync(silent: true);
            }
        }
    }

    private async Task PushFrameAsync(double durationMs, bool advanced)
    {
        if (_module is null || _engine is null)
        {
            return;
        }

        var world = _engine.World;
        if (_terrainVersion != _engine.TerrainVersion)
        {
            _terrainVersion = _engine.TerrainVersion;
            var tiles = new byte[world.Tiles.Length];
            for (var i = 0; i < tiles.Length; i++)
            {
                tiles[i] = (byte)world.Tiles[i];
            }

            await _module.InvokeVoidAsync("setTerrain", world.Width, world.Height, tiles);
        }

        var elves = world.Elves;
        var piles = world.Piles;
        var buildings = world.Buildings;
        var fields = world.Fields;
        var animals = world.Animals;
        var data = new double[6 + elves.Count * ElfStride + piles.Count * 4 + buildings.Count * 5 + fields.Count * 4 + animals.Count * 5];
        var labels = new string[elves.Count];
        var names = new string[elves.Count];
        data[0] = world.Hour;
        data[1] = elves.Count;
        data[2] = piles.Count;
        data[3] = buildings.Count;
        data[4] = fields.Count;
        data[5] = animals.Count;

        _elfIndex.Clear();
        for (var i = 0; i < elves.Count; i++)
        {
            _elfIndex[elves[i].Id] = i;
        }

        var bubbleTicks = Math.Max(2, _speed / 10);
        var activities = _activityCache.Length == elves.Count && advanced && Environment.TickCount64 - _activityAt < 250
            ? _activityCache
            : new string[elves.Count];
        var refreshActivities = !ReferenceEquals(activities, _activityCache);
        if (refreshActivities)
        {
            _activityCache = activities;
            _activityAt = Environment.TickCount64;
        }
        var voiceWords = new List<string>();
        var voiceData = new List<double>();
        var o = 6;
        for (var i = 0; i < elves.Count; i++)
        {
            var elf = elves[i];
            var previous = advanced && _lastPositions.TryGetValue(elf.Id, out var p) ? p : (elf.X, elf.Y);
            var speaking = elf.Utterance is not null && world.Tick - elf.UtteranceTick < bubbleTicks;
            data[o] = previous.Item1;
            data[o + 1] = previous.Item2;
            data[o + 2] = elf.X;
            data[o + 3] = elf.Y;
            data[o + 4] = elf.Hue;
            data[o + 5] = elf.Action == ElfAction.Rest && elf.ActionProgress > 0 ? 1 : 0;
            data[o + 6] = elf.IsToddler ? 2 : elf.IsChild ? 1 : 0;
            data[o + 7] = elf.Id == _selectedElf ? 1 : 0;
            data[o + 8] = (elf.HasTool ? 1 : 0) + (elf.HasBow ? 2 : 0);
            data[o + 9] = elf.Count(ResourceType.Gift) > 0 ? 1 : 0;
            data[o + 10] = speaking && elf.UtteranceTo is { } to && _elfIndex.TryGetValue(to, out var listener) ? listener : -1;
            data[o + 11] = (int)elf.Action;
            data[o + 12] = elf.Inventory.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Select(kv => (int)kv.Key).FirstOrDefault(-1);
            data[o + 13] = elf.ActionProgress > 0 ? 1 : 0;
            var hunting = elf.Action == ElfAction.Hunt && elf.TargetId is not null;
            data[o + 14] = hunting ? elf.TargetX : -1;
            data[o + 15] = hunting ? elf.TargetY : -1;
            labels[i] = speaking ? elf.Utterance! + "!" : "";
            if (refreshActivities)
            {
                activities[i] = Format.Activity(_engine, elf);
            }

            // Each elf has its own voice: hue and age set the pitch, sociability the tempo.
            if (elf.Utterance is not null && elf.UtteranceTick > _lastVoiceTick && elf.Utterance != "!!")
            {
                voiceWords.Add(elf.Utterance);
                voiceData.Add(i);
                voiceData.Add(Math.Min(2, 1.75 + elf.Hue / 360 * 0.2 + (elf.IsChild ? 0.1 : 0)));
                voiceData.Add(1.2 + elf.Personality.Sociability * 0.35);
            }
            names[i] = elf.Name;
            _lastPositions[elf.Id] = (elf.X, elf.Y);
            o += ElfStride;
        }

        foreach (var pile in piles)
        {
            data[o] = pile.X;
            data[o + 1] = pile.Y;
            data[o + 2] = (int)pile.Type;
            data[o + 3] = pile.Amount;
            o += 4;
        }

        foreach (var building in buildings)
        {
            data[o] = building.X;
            data[o + 1] = building.Y;
            data[o + 2] = (int)building.Type;
            data[o + 3] = building.Completed ? 1 : 0;
            data[o + 4] = building.Progress;
            o += 5;
        }

        foreach (var field in fields)
        {
            data[o] = field.X;
            data[o + 1] = field.Y;
            data[o + 2] = field.Growth;
            data[o + 3] = field.Wild ? 1 : 0;
            o += 4;
        }

        foreach (var animal in animals)
        {
            var previous = advanced && _lastPositions.TryGetValue(animal.Id, out var p) ? p : (animal.X, animal.Y);
            data[o] = previous.Item1;
            data[o + 1] = previous.Item2;
            data[o + 2] = animal.X;
            data[o + 3] = animal.Y;
            data[o + 4] = animal.Kind switch
            {
                AnimalKind.Wolf => 1,
                AnimalKind.Lokatepe => 3,
                AnimalKind.Vezero => 4,
                _ => animal.TamedBy is null ? 0 : 2
            };
            _lastPositions[animal.Id] = (animal.X, animal.Y);
            o += 5;
        }

        if (_lastPositions.Count > (elves.Count + animals.Count) * 2)
        {
            var alive = elves.Select(e => e.Id).Concat(animals.Select(a => a.Id)).ToHashSet();
            foreach (var id in _lastPositions.Keys.Where(id => !alive.Contains(id)).ToList())
            {
                _lastPositions.Remove(id);
            }
        }

        var settlements = world.Settlements;
        var settlementData = settlements.SelectMany(s => new double[] { s.X, s.Y, (int)s.Kind }).ToArray();
        var settlementNames = settlements.Select(s => s.Name).ToArray();
        _lastVoiceTick = world.Tick;

        await _module.InvokeVoidAsync("pushFrame", data, labels, names, durationMs);
        var audible = _soundEnabled && _speed <= 20;
        await _module.InvokeVoidAsync("pushExtras", activities, settlementData, settlementNames,
            audible ? voiceWords.ToArray() : Array.Empty<string>(), voiceData.ToArray(), audible);
    }

    private async Task DrawChartsAsync()
    {
        if (_module is null || _engine is null)
        {
            return;
        }

        var history = _engine.World.History;
        var step = Math.Max(1, history.Count / 400);
        var samples = history.Where((_, i) => i % step == 0 || i == history.Count - 1).ToList();

        await _module.InvokeVoidAsync("drawChart", _populationChart, new[]
        {
            new ChartSeries(Ui.T("series.population"), "#7fd1ff", samples.Select(s => (double)s.Population).ToArray()),
            new ChartSeries(Ui.T("series.families"), "#ffb86b", samples.Select(s => (double)s.Families).ToArray()),
            new ChartSeries(Ui.T("series.buildings"), "#c3a6ff", samples.Select(s => (double)s.Buildings).ToArray())
        });
        await _module.InvokeVoidAsync("drawChart", _languageChart, new[]
        {
            new ChartSeries(Ui.T("series.words"), "#8af78a", samples.Select(s => (double)s.KnownWords).ToArray())
        });
        await _module.InvokeVoidAsync("drawChart", _moodChart, new[]
        {
            new ChartSeries(Ui.T("series.happiness"), "#ffe66b", samples.Select(s => s.AverageHappiness).ToArray(), 1),
            new ChartSeries(Ui.T("series.hunger"), "#ff7b7b", samples.Select(s => s.AverageHunger).ToArray(), 1)
        });
    }

    private record ChartSeries(string Label, string Color, double[] Values, double? Max = null);

    [JSInvokable]
    public async Task OnCanvasClick(int x, int y)
    {
        if (_engine is null)
        {
            return;
        }

        switch (_tool)
        {
            case PlayerTool.Inspect:
                var elf = _engine.ElfNear(x, y, 2);
                if (elf is not null)
                {
                    SelectElf(elf.Id);
                }

                break;
            case PlayerTool.Cookies:
                _engine.DropCookies(x, y);
                break;
            case PlayerTool.Magic:
                _engine.AddMagic(x, y);
                break;
            case PlayerTool.Gift:
                _engine.SpawnGift(x, y);
                break;
            case PlayerTool.Tool:
                _engine.SpawnTool(x, y);
                break;
            case PlayerTool.Reindeer:
                _engine.SpawnReindeer(x, y);
                break;
            case PlayerTool.Wolf:
                _engine.SpawnWolf(x, y);
                break;
            case PlayerTool.Lokatepe:
                _engine.SpawnLokatepe(x, y);
                break;
            case PlayerTool.Vezero:
                _engine.SpawnVezero(x, y);
                break;
        }

        await PushFrameAsync(1, advanced: false);
        StateHasChanged();
    }

    [JSInvokable]
    public void OnFollowChanged(bool follow)
    {
        _follow = follow;
        StateHasChanged();
    }

    private async Task ZoomAsync(double factor)
    {
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("zoomBy", factor);
        }
    }

    private async Task ResetViewAsync()
    {
        _follow = false;
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("setFollow", false);
            await _module.InvokeVoidAsync("resetView");
        }
    }

    private async Task ToggleFollowAsync()
    {
        _follow = !_follow && SelectedElf is not null;
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("setFollow", _follow);
        }
    }

    private void SelectElf(Guid id)
    {
        _selectedElf = id;
        _tab = "elf";
        _ = PushFrameAsync(1, advanced: false);
    }

    /// <summary>Selects an elf and makes the map jump to it and follow it, without leaving the current tab.</summary>
    private async Task FocusElfAsync(Guid id)
    {
        if (_engine?.World.FindElf(id) is null)
        {
            return;
        }

        _selectedElf = id;
        _follow = true;
        await PushFrameAsync(1, advanced: false);
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("setFollow", true);
        }
    }

    private void ClearSelection()
    {
        _selectedElf = null;
        _tab = "elves";
        if (_follow)
        {
            _ = ToggleFollowAsync();
        }

        _ = PushFrameAsync(1, advanced: false);
    }

    private void ShowTab(string tab)
    {
        _tab = tab;
        _chartsDirty = true;
    }

    private void SetSpeed(int speed) => _speed = speed;

    private async Task ToggleSoundAsync()
    {
        _soundEnabled = !_soundEnabled;
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("setSound", _soundEnabled, Ui.IsHungarian ? "hu-HU" : "en-US");
        }
    }

    private void SelectTool(PlayerTool tool) => _tool = tool;

    private async Task ToggleLanguageAsync()
    {
        Ui.Lang = Ui.IsHungarian ? Texts.English : Texts.Hungarian;
        _chartsDirty = true;
        if (_module is not null)
        {
            await _module.InvokeAsync<bool>("save", LanguageKey, Ui.Lang);
            if (_soundEnabled)
            {
                await _module.InvokeVoidAsync("setSound", true, Ui.IsHungarian ? "hu-HU" : "en-US");
            }
        }
    }

    private void ShowStatus(string message)
    {
        _status = message;
        _statusUntil = DateTime.UtcNow.AddSeconds(5);
    }

    private async Task SaveAsync(bool silent)
    {
        if (_module is null || _engine is null)
        {
            return;
        }

        var json = SaveSerializer.Serialize(_engine.World);
        var saved = await _module.InvokeAsync<bool>("save", SaveKey, json);
        if (!silent || !saved)
        {
            ShowStatus(saved ? Ui.T("status.saved", _engine.World.Day, json.Length / 1024) : Ui.T("status.saveFailed"));
        }
    }

    private async Task NewWorldAsync()
    {
        if (!_confirmNew)
        {
            _confirmNew = true;
            _ = Task.Delay(4000).ContinueWith(_ =>
            {
                _confirmNew = false;
                InvokeAsync(StateHasChanged);
            });
            return;
        }

        _confirmNew = false;
        await StartNewWorldAsync(_engine!.Settings.Clone());
    }

    private async Task CloseSettingsAsync()
    {
        _showSettings = false;
        await SaveAsync(silent: true);
    }

    private async Task StartNewWorldAsync(SimulationSettings settings)
    {
        _showSettings = false;
        SetEngine(SimulationEngine.CreateNew(Random.Shared.Next(), settings));
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("setFollow", false);
            await _module.InvokeVoidAsync("resetView");
        }

        await PushFrameAsync(1, advanced: false);
        await SaveAsync(silent: true);
        ShowStatus(Ui.T("status.newWorld"));
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        if (_engine is not null)
        {
            _engine.EventLogged -= OnEventLogged;
        }

        if (_module is not null)
        {
            try
            {
                if (_engine is not null)
                {
                    await _module.InvokeAsync<bool>("save", SaveKey, SaveSerializer.Serialize(_engine.World));
                }

                await _module.InvokeVoidAsync("dispose");
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
        }

        _selfReference?.Dispose();
        _cts.Dispose();
    }
}
