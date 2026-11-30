using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Eto.Drawing;
using Eto.Forms;
using Quviai.Rhino.Api;
using Rhino;
using QStyles = Quviai.Rhino.Api.Styles;

namespace Quviai.Rhino.UI
{
    /// <summary>Dockable QUVIAI panel: account, viewport render and 3D object generation.</summary>
    [Guid("9c41d6a2-7f3b-4e0a-b1f5-6d2e8a4c0b93")]
    public sealed class QuviaiPanel : Panel
    {
        private static readonly TimeSpan RenderTimeout = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan ObjectTimeout = TimeSpan.FromMinutes(20);

        // account
        private readonly StackLayout _accountBox = new StackLayout { Spacing = 6, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        private readonly TextBox _email = new TextBox { PlaceholderText = "Email" };
        private readonly PasswordBox _password = new PasswordBox();
        private readonly Label _accountStatus = new Label { Wrap = WrapMode.Word };

        // render
        private readonly DropDown _category = new DropDown();
        private readonly DropDown _style = new DropDown();
        private readonly DropDown _renderType = new DropDown();
        private readonly DropDown _dayTime = new DropDown();
        private readonly DropDown _weather = new DropDown();
        private readonly TextArea _prompt = new TextArea { Height = 70, Wrap = true, AcceptsTab = false };
        private readonly Button _renderButton = new Button { Text = "Render active viewport" };
        private readonly ProgressBar _renderProgress = new ProgressBar { MinValue = 0, MaxValue = 100, Visible = false };
        private readonly Label _renderStatus = new Label { Wrap = WrapMode.Word };

        // 3D object
        private readonly RadioButtonList _objMode = new RadioButtonList { Orientation = Orientation.Horizontal, Spacing = new Size(12, 0) };
        private readonly TextBox _objPrompt = new TextBox { PlaceholderText = "e.g. a mid-century lounge chair" };
        private readonly FilePicker _objImage = new FilePicker { FileAction = Eto.FileAction.OpenFile };
        private readonly Button _objButton = new Button { Text = "Generate 3D object" };
        private readonly ProgressBar _objProgress = new ProgressBar { MinValue = 0, MaxValue = 100, Visible = false };
        private readonly Label _objStatus = new Label { Wrap = WrapMode.Word };

        private CancellationTokenSource? _renderCts;
        private CancellationTokenSource? _objCts;

        public QuviaiPanel(uint documentSerialNumber) : this() { }

        public QuviaiPanel()
        {
            var plugin = QuviaiPlugIn.Instance!;
            Fill(_category, new[] { new QStyles.Option("Architectural", "architectural"), new QStyles.Option("General", "general") },
                 plugin.GetOption("category", "architectural"));
            FillStyles(plugin.GetOption("style", "no style"));
            Fill(_renderType, QStyles.RenderTypes, plugin.GetOption("render_type", "exterior"));
            Fill(_dayTime, QStyles.DayTimes, plugin.GetOption("day_time", "day"));
            Fill(_weather, QStyles.Weathers, plugin.GetOption("weather", "sunny"));
            _prompt.Text = plugin.GetOption("prompt", "");
            _objMode.Items.Add(new ListItem { Text = "From prompt", Key = "prompt" });
            _objMode.Items.Add(new ListItem { Text = "From image", Key = "image" });
            _objMode.SelectedKey = "prompt";
            _objImage.Filters.Add(new FileFilter("Images", ".png", ".jpg", ".jpeg", ".webp"));
            _password.PasswordChar = '•';

            _category.SelectedKeyChanged += (s, e) => { FillStyles("no style"); UpdateEnabled(); };
            _renderType.SelectedKeyChanged += (s, e) => UpdateEnabled();
            _objMode.SelectedKeyChanged += (s, e) => UpdateEnabled();
            _renderButton.Click += async (s, e) => await OnRenderAsync();
            _objButton.Click += async (s, e) => await OnObjectAsync();

            Content = new Scrollable
            {
                Border = BorderType.None,
                Content = new StackLayout
                {
                    Padding = new Padding(10),
                    Spacing = 10,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Items =
                    {
                        Header(),
                        Section("Account", _accountBox),
                        Section("Render", RenderLayout()),
                        Section("3D object", ObjectLayout()),
                        new Label
                        {
                            Text = "Rhinoceros is a registered trademark of Robert McNeel & Associates. QUVIAI is not affiliated with McNeel.",
                            Wrap = WrapMode.Word, Font = SystemFonts.Default(8), TextColor = Colors.Gray,
                        },
                    },
                },
            };
            BuildAccount();
            UpdateEnabled();
        }

        // ------------------------------------------------------------------ layout

        private static Control Header()
        {
            var logo = Icons.Logo();
            var title = new Label { Text = "QUVIAI", Font = SystemFonts.Bold(13) };
            if (logo == null) return title;
            return new StackLayout
            {
                Orientation = Orientation.Horizontal, Spacing = 8, VerticalContentAlignment = VerticalAlignment.Center,
                Items = { new ImageView { Image = logo, Size = new Size(24, 24) }, title },
            };
        }

        private static Control Section(string title, Control body) => new GroupBox
        {
            Text = title,
            Padding = new Padding(8),
            Content = body,
        };

        private static Control Row(string label, Control c) => new TableLayout
        {
            Spacing = new Size(6, 0),
            Rows = { new TableRow(new TableCell(new Label { Text = label, Width = 90, VerticalAlignment = VerticalAlignment.Center }), new TableCell(c, true)) },
        };

        private Control RenderLayout() => new StackLayout
        {
            Spacing = 6,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                Row("Category", _category),
                Row("Style", _style),
                Row("Render type", _renderType),
                Row("Time of day", _dayTime),
                Row("Weather", _weather),
                new Label { Text = "Prompt (optional)" },
                _prompt,
                _renderButton,
                _renderProgress,
                _renderStatus,
            },
        };

        private Control ObjectLayout() => new StackLayout
        {
            Spacing = 6,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items = { _objMode, _objPrompt, _objImage, _objButton, _objProgress, _objStatus },
        };

        private void BuildAccount()
        {
            var plugin = QuviaiPlugIn.Instance!;
            _accountBox.Items.Clear();
            if (plugin.Client.IsLoggedIn)
            {
                var refresh = new Button { Text = "Refresh credits" };
                var logout = new Button { Text = "Log out" };
                refresh.Click += async (s, e) => await RefreshCreditsAsync();
                logout.Click += (s, e) =>
                {
                    plugin.Client.Logout();
                    _accountStatus.Text = "Logged out.";
                    BuildAccount();
                    UpdateEnabled();
                };
                _accountBox.Items.Add(_accountStatus);
                _accountBox.Items.Add(new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, Items = { refresh, logout } });
                _ = RefreshCreditsAsync();
            }
            else
            {
                var login = new Button { Text = "Log in" };
                var google = new Button { Text = "Log in with Google" };
                var signup = new LinkButton { Text = "No account? Create one for free at quvi.ai" };
                login.Click += async (s, e) => await LoginAsync(google: false, login, google);
                google.Click += async (s, e) => await LoginAsync(google: true, login, google);
                _password.KeyDown += async (s, e) => { if (e.Key == Keys.Enter) await LoginAsync(false, login, google); };
                signup.Click += (s, e) => GoogleLogin.OpenBrowser("https://quvi.ai/");
                _accountStatus.Text = "Log in with your QUVIAI account to render. Credits are used from your account.";
                _accountBox.Items.Add(_accountStatus);
                _accountBox.Items.Add(_email);
                _accountBox.Items.Add(_password);
                _accountBox.Items.Add(new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, Items = { login, google } });
                _accountBox.Items.Add(signup);
            }
        }

        private void FillStyles(string selected)
        {
            var list = (string?)_category.SelectedKey == "general" ? QStyles.General : QStyles.Architectural;
            Fill(_style, list, selected);
        }

        private static void Fill(DropDown dd, System.Collections.Generic.IEnumerable<QStyles.Option> options, string selected)
        {
            dd.Items.Clear();
            foreach (var o in options) dd.Items.Add(new ListItem { Text = o.Label, Key = o.Value });
            dd.SelectedKey = selected;
            if (dd.SelectedIndex < 0) dd.SelectedIndex = 0;
        }

        private void UpdateEnabled()
        {
            var loggedIn = QuviaiPlugIn.Instance!.Client.IsLoggedIn;
            var arch = (string?)_category.SelectedKey != "general";
            var type = _renderType.SelectedKey;
            _renderType.Enabled = arch;
            _dayTime.Enabled = arch && (type == "exterior" || type == "interior");
            _weather.Enabled = arch && type == "exterior";
            _renderButton.Enabled = loggedIn && _renderCts == null;
            var fromImage = _objMode.SelectedKey == "image";
            _objPrompt.Visible = !fromImage;
            _objImage.Visible = fromImage;
            _objButton.Enabled = loggedIn && _objCts == null;
            if (!loggedIn)
            {
                if (_renderCts == null) _renderStatus.Text = "Log in to render.";
                if (_objCts == null) _objStatus.Text = "Log in to generate 3D objects.";
            }
            else
            {
                if (_renderCts == null && _renderStatus.Text == "Log in to render.") _renderStatus.Text = "";
                if (_objCts == null && _objStatus.Text == "Log in to generate 3D objects.") _objStatus.Text = "";
            }
        }

        // ------------------------------------------------------------------ account actions

        private async Task LoginAsync(bool google, Button login, Button googleButton)
        {
            var client = QuviaiPlugIn.Instance!.Client;
            login.Enabled = googleButton.Enabled = false;
            try
            {
                if (google)
                {
                    _accountStatus.Text = "Your browser opened. Finish the Google login there…";
                    await GoogleLogin.LoginAsync(client, CancellationToken.None);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrEmpty(_password.Text))
                    {
                        _accountStatus.Text = "Enter your email and password.";
                        return;
                    }
                    _accountStatus.Text = "Logging in…";
                    await client.LoginAsync(_email.Text.Trim(), _password.Text);
                }
                _password.Text = "";
                BuildAccount();
                UpdateEnabled();
            }
            catch (Exception ex)
            {
                _accountStatus.Text = Friendly(ex);
            }
            finally
            {
                login.Enabled = googleButton.Enabled = true;
            }
        }

        private async Task RefreshCreditsAsync()
        {
            var client = QuviaiPlugIn.Instance!.Client;
            try
            {
                _accountStatus.Text = "Logged in · checking credits…";
                var credits = await client.GetCreditsAsync();
                _accountStatus.Text = credits >= 0 ? $"Logged in · {credits} credits" : "Logged in";
            }
            catch (QuviAuthException)
            {
                client.Logout();
                BuildAccount();
                UpdateEnabled();
                _accountStatus.Text = "Your session expired. Please log in again.";
            }
            catch (Exception ex)
            {
                _accountStatus.Text = "Logged in · " + Friendly(ex);
            }
        }

        // ------------------------------------------------------------------ render

        private async Task OnRenderAsync()
        {
            var plugin = QuviaiPlugIn.Instance!;
            var doc = RhinoDoc.ActiveDoc;
            if (doc == null) { _renderStatus.Text = "Open a document first."; return; }

            var arch = (string?)_category.SelectedKey != "general";
            var type = arch ? _renderType.SelectedKey : null;
            var request = new RenderRequest
            {
                Prompt = (_prompt.Text ?? "").Trim(),
                Style = _style.SelectedKey ?? "no style",
                RenderType = type,
                DayTime = arch && (type == "exterior" || type == "interior") ? _dayTime.SelectedKey : null,
                Weather = arch && type == "exterior" ? _weather.SelectedKey : null,
            };
            plugin.SetOption("category", _category.SelectedKey ?? "architectural");
            plugin.SetOption("style", request.Style);
            plugin.SetOption("render_type", _renderType.SelectedKey ?? "exterior");
            plugin.SetOption("day_time", _dayTime.SelectedKey ?? "day");
            plugin.SetOption("weather", _weather.SelectedKey ?? "sunny");
            plugin.SetOption("prompt", request.Prompt ?? "");

            string viewName;
            try
            {
                request.ImageBase64 = Capture.ActiveViewBase64(doc, out viewName);   // UI thread
            }
            catch (Exception ex)
            {
                _renderStatus.Text = "Viewport capture failed: " + ex.Message;
                return;
            }

            _renderCts = new CancellationTokenSource();
            UpdateEnabled();
            _renderProgress.Visible = true;
            _renderProgress.Indeterminate = true;
            _renderStatus.Text = $"Sending “{viewName}” view…";
            try
            {
                var client = plugin.Client;
                var taskId = await client.SubmitRenderAsync(request, _renderCts.Token);
                var progress = new Progress<TaskProgress>(p => ShowProgress(_renderProgress, _renderStatus, p, "Rendering"));
                var result = await client.WaitAsync(taskId, progress, RenderTimeout, _renderCts.Token);
                var output = QuviClient.FirstOutput(result) ?? throw new QuviException("The render finished but returned no image.");
                var bytes = await client.GetOutputBytesAsync(output, _renderCts.Token);
                var path = Output.Save(bytes, "render", viewName);
                _renderStatus.Text = "Done. Saved to " + path;
                new ResultWindow(bytes, path, request.Prompt).Show();
                _ = RefreshCreditsAsync();
            }
            catch (Exception ex)
            {
                _renderStatus.Text = Friendly(ex);
                if (ex is QuviAuthException) { plugin.Client.Logout(); BuildAccount(); }
            }
            finally
            {
                _renderCts?.Dispose();
                _renderCts = null;
                _renderProgress.Visible = false;
                UpdateEnabled();
            }
        }

        // ------------------------------------------------------------------ 3D object

        private async Task OnObjectAsync()
        {
            var plugin = QuviaiPlugIn.Instance!;
            string? prompt = null, image = null;
            if (_objMode.SelectedKey == "image")
            {
                var file = _objImage.FilePath;
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) { _objStatus.Text = "Choose an image file first."; return; }
                image = Convert.ToBase64String(File.ReadAllBytes(file));
            }
            else
            {
                prompt = (_objPrompt.Text ?? "").Trim();
                if (prompt.Length == 0) { _objStatus.Text = "Describe the object first."; return; }
            }

            _objCts = new CancellationTokenSource();
            UpdateEnabled();
            _objProgress.Visible = true;
            _objProgress.Indeterminate = true;
            _objStatus.Text = "Submitting…";
            try
            {
                var client = plugin.Client;
                var taskId = await client.SubmitObjectAsync(prompt, image, _objCts.Token);
                var progress = new Progress<TaskProgress>(p => ShowProgress(_objProgress, _objStatus, p, "Generating"));
                var result = await client.WaitAsync(taskId, progress, ObjectTimeout, _objCts.Token);
                var output = QuviClient.FirstOutput(result);
                byte[] glb = output != null && (output.StartsWith("http") || output.StartsWith("//"))
                    ? await client.GetOutputBytesAsync(output, _objCts.Token)
                    : await client.DownloadObjectAsync(taskId, _objCts.Token);
                var path = Output.Save(glb, "object", prompt ?? "image", ".glb");
                // Continuations run on Rhino's UI thread (Eto synchronization context), so the document can be used here.
                var doc = RhinoDoc.ActiveDoc;
                var imported = false;
                try { imported = doc != null && doc.Import(path); }
                catch { imported = false; }
                doc?.Views.Redraw();
                _objStatus.Text = imported
                    ? "Done. The object was imported into the document (also saved to " + path + ")."
                    : "Done. Saved to " + path + " — use File > Import to bring it into Rhino.";
                _ = RefreshCreditsAsync();
            }
            catch (Exception ex)
            {
                _objStatus.Text = Friendly(ex);
                if (ex is QuviAuthException) { plugin.Client.Logout(); BuildAccount(); }
            }
            finally
            {
                _objCts?.Dispose();
                _objCts = null;
                _objProgress.Visible = false;
                UpdateEnabled();
            }
        }

        // ------------------------------------------------------------------ helpers

        private static void ShowProgress(ProgressBar bar, Label label, TaskProgress p, string verb)
        {
            if (p.Percent is double pct && pct > 0)
            {
                bar.Indeterminate = false;
                bar.Value = (int)Math.Clamp(pct, 0, 100);
            }
            label.Text = p.Status switch
            {
                "queued" or "pending" or "waiting" when p.QueuePosition > 0 => $"In queue (position {p.QueuePosition})…",
                "queued" or "pending" or "waiting" => "In queue…",
                _ => $"{verb}…" + (string.IsNullOrEmpty(p.Eta) ? "" : $" about {p.Eta} left"),
            };
        }

        private static string Friendly(Exception ex) => ex switch
        {
            QuviException q => q.Message,
            OperationCanceledException => "Cancelled.",
            _ => "Something went wrong: " + ex.Message,
        };
    }
}
