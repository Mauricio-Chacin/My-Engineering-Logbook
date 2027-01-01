using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Godot;
using MyEngineeringLogbook.Logbook.Export;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// The GitHub strip inside the git menu:
///   signed out -> "Sign in with GitHub" (shows a code, opens the browser)
///   signed in  -> pick repository, branch and folder, or sign out.
/// </summary>
public partial class GitPanel : PanelContainer
{
    public event Action UploadRequested;
    public event Action SaveFilesRequested;
    private AppSettings _settings;
    private Label _status, _code;
    private Button _signIn, _signOut, _upload;
    private OptionButton _repo, _branch;
    private LineEdit _folder;
    private VBoxContainer _pickers;
    private CancellationTokenSource _cancel;
    private bool _listsLoaded;

    public void Setup(AppSettings settings)
    {
        _settings = settings;
        AddThemeStyleboxOverride("panel", PaperStyle.Box(PaperStyle.Paper));
        CustomMinimumSize = new Vector2(440, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        AddChild(box);

        _status = Text(box, 18, PaperStyle.Ink);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _code = Text(box, 40, PaperStyle.Red);
        _code.AddThemeFontOverride("font", PaperStyle.Abril);
        _code.HorizontalAlignment = HorizontalAlignment.Center;

        _signIn = Btn(box, "Sign in with GitHub", SignIn);

        _pickers = new VBoxContainer();
        box.AddChild(_pickers);
        _repo = Picker("REPO");
        _repo.ItemSelected += _ => LoadBranches(_repo.GetItemText(_repo.Selected), null);
        _branch = Picker("BRANCH");
        _branch.ItemSelected += _ => Save();                 // choices are saved right away
        _folder = new LineEdit { Text = settings.Folder, PlaceholderText = "folder (empty = top level)", CustomMinimumSize = new Vector2(0, 40) };
        _folder.AddThemeFontOverride("font", PaperStyle.Jost);
        _folder.AddThemeStyleboxOverride("normal", PaperStyle.Box(Colors.White, 1, 0));
        _folder.AddThemeColorOverride("font_color", PaperStyle.Ink);
        Row("FOLDER", _folder);
        _folder.TextChanged += _ => Save();
        _upload = Btn(box, "", () => UploadRequested?.Invoke());
        _signOut = Btn(box, "Sign out", SignOut);
        Btn(box, "Save the PDFs in a folder...", () => SaveFilesRequested?.Invoke());
        ShowState();
    }

    /// <summary>Called when the menu opens: fill the repository list once.</summary>
    public void OnOpened()
    {
        ShowState();
        int waiting = _settings.GitHubReady ? EntryFiles.Waiting().Count : 0;
        _upload.Visible = waiting > 0;
        _upload.Text = waiting == 1 ? "Upload 1 entry that is not there yet" : $"Upload {waiting} entries that are not there yet";
        if (Signed && !_listsLoaded) LoadRepos();
    }

    public bool Signed => _settings.GitHubToken.Length > 0;

    private void ShowState()
    {
        _upload.Visible = false;
        _signIn.Visible = !Signed;
        _code.Visible = false;
        _pickers.Visible = _signOut.Visible = Signed;
        if (!GitHubAuth.Configured)
            _status.Text = "GitHub sign-in is not set up in this build yet (README: \"GitHub sign-in\").";
        else if (!Signed)
            _status.Text = "Sign in once. Sealed entries are then committed as PDFs to the repository you pick.";
        else
            _status.Text = $"Signed in as {_settings.GitHubLogin} until {_settings.SignInExpires:MMM d}." +
                (_settings.GitHubReady ? $"\nEntries go to {_settings.Repo} ({_settings.Branch})." : "\nPick a repository:");
        _signIn.Disabled = !GitHubAuth.Configured;
    }

    // ---- Sign in / out ---------------------------------------------------------

    public async void SignIn()
    {
        try
        {
            _signIn.Disabled = true;
            _status.Text = "Asking GitHub for a code...";
            GitHubAuth.DeviceCode d = await GitHubAuth.StartAsync();
            _code.Text = d.UserCode;
            _code.Visible = true;
            _signIn.Visible = false;                  // nothing to press while we wait
            DisplayServer.ClipboardSet(d.UserCode);
            _status.Text = $"Your browser opens {d.VerifyUrl}. Paste this code there (it is already copied) and approve:";
            if (OS.GetEnvironment("LOGBOOK_GITHUB_WEB") == "") OS.ShellOpen(d.VerifyUrl);        // not for the pretend server of the tests

            _cancel = new CancellationTokenSource();
            _settings.GitHubToken = await GitHubAuth.WaitForTokenAsync(d, _cancel.Token);
            _settings.SignIn(_settings.GitHubToken, await GitHubClient.UserLoginAsync(_settings));
            ShowState();
            LoadRepos();
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            _settings.GitHubToken = "";
            ShowState();
            _status.Text = e.Message;
        }
    }

    private void SignOut()
    {
        _cancel?.Cancel();
        _settings.SignOut();
        _listsLoaded = false;
        _repo.Clear();
        _branch.Clear();
        ShowState();
    }

    public override void _ExitTree() => _cancel?.Cancel();

    // ---- Repository and branch lists --------------------------------------------

    private async void LoadRepos()
    {
        try
        {
            _repo.Clear();
            _repo.AddItem("loading...");
            List<string> repos = await GitHubClient.RepositoriesAsync(_settings);
            _repo.Clear();
            foreach (string r in repos) _repo.AddItem(r);
            int i = Math.Max(0, repos.IndexOf(_settings.Repo));
            if (repos.Count == 0) { _status.Text = "No repositories you can write to. Create one on GitHub first."; return; }
            _repo.Select(i);
            _listsLoaded = true;
            LoadBranches(repos[i], _settings.Branch);
        }
        catch (Exception e) { Failed(e); }
    }

    /// <summary>A 401 means GitHub no longer accepts the sign-in: ask for a new one.</summary>
    private void Failed(Exception e)
    {
        if (e.Message.Contains(" 401"))
        {
            _settings.SignOut();
            _listsLoaded = false;
            ShowState();
            _status.Text = "GitHub ended this sign-in. Please sign in again.";
        }
        else _status.Text = e.Message;
    }

    private async void LoadBranches(string repo, string wanted)
    {
        try
        {
            _branch.Clear();
            List<string> branches = await GitHubClient.BranchesAsync(_settings, repo);
            foreach (string b in branches) _branch.AddItem(b);
            _branch.Select(Math.Max(0, branches.IndexOf(wanted ?? "")));
            Save();
        }
        catch (Exception e) { Failed(e); }
    }

    public void Save()
    {
        if (_repo.Selected < 0 || _branch.Selected < 0 || !_listsLoaded) return;
        _settings.Repo = _repo.GetItemText(_repo.Selected);
        _settings.Branch = _branch.GetItemText(_branch.Selected);
        _settings.Folder = _folder.Text.Trim().Trim('/');
        _settings.Save();
        ShowState();
    }

    // ---- Small builders -------------------------------------------------------

    private static Label Text(Container parent, int size, Color color)
    {
        var l = new Label { CustomMinimumSize = new Vector2(420, 0) };
        l.AddThemeFontOverride("font", PaperStyle.Jost);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        parent.AddChild(l);
        return l;
    }

    private static Button Btn(Container parent, string text, Action onPress)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 46) };
        PaperStyle.Chip(b);
        b.Pressed += onPress;
        parent.AddChild(b);
        return b;
    }

    private OptionButton Picker(string label)
    {
        var o = new OptionButton { CustomMinimumSize = new Vector2(310, 40), FitToLongestItem = false, ClipText = true };
        PaperStyle.Chip(o);                       // paper look instead of the dark default
        o.AddThemeFontSizeOverride("font_size", 18);
        Row(label, o);
        return o;
    }

    private void Row(string label, Control field)
    {
        var row = new HBoxContainer();
        var l = new Label { Text = label, CustomMinimumSize = new Vector2(100, 0), VerticalAlignment = VerticalAlignment.Center };
        l.AddThemeFontOverride("font", PaperStyle.Jost);
        l.AddThemeFontSizeOverride("font_size", 17);
        l.AddThemeColorOverride("font_color", new Color("A68577"));
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(l);
        row.AddChild(field);
        _pickers.AddChild(row);
    }
}
