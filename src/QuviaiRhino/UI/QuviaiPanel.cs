using System;
using System.IO;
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
        private const string SiteUrl = "https://quvi.ai/";
        private const string LibraryUrl = "https://quvi.ai/app";
        private const string PricingUrl = "https://quvi.ai/pricing/";

        private static readonly TimeSpan RenderTimeout = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan ObjectTimeout = TimeSpan.FromMinutes(20);

        // Shown until the live prices load (public /api/operations/credit-costs/).
        private static int _renderCost = 2;
        private static int _objectCost = 10;

        private static readonly Color Muted = Color.FromArgb(128, 128, 128);
        // QUVIAI brand (logo) colors
        private static readonly Color Brand = Color.FromArgb(0, 196, 78);
        private static readonly Color BrandInk = Color.FromArgb(10, 10, 47);
        private static readonly Color Accent = Brand;
        // translucent so it works on both Rhino's light and dark themes
        private static readonly Color CardBack = Color.FromArgb(128, 128, 128, 36);
        private static readonly Color DisabledBack = Color.FromArgb(128, 128, 128, 70);
        private static readonly Color ErrorColor = Color.FromArgb(214, 69, 65);

        // account
        private readonly StackLayout _accountBox = new StackLayout { Spacing = 8, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        private readonly TextBox _email = new TextBox { PlaceholderText = "Email" };
        private readonly PasswordBox _password = new PasswordBox { PasswordChar = '•' };
        private readonly Label _accountStatus = new Label { Wrap = WrapMode.Word };
        private readonly Label _creditsValue = new Label { Font = SystemFonts.Bold(16) };
        private readonly Label _accountEmail = new Label { TextColor = Muted, Font = SystemFonts.Default(8.5f), Wrap = WrapMode.Word };

        // render
        private readonly DropDown _category = new DropDown();
        private readonly DropDown _style = new DropDown();
        private readonly DropDown _renderType = new DropDown();
        private readonly DropDown _dayTime = new DropDown();
        private readonly DropDown _weather = new DropDown();
        private readonly TextArea _prompt = new TextArea { Height = 64, Wrap = true, AcceptsTab = false };
        private readonly Button _renderButton = new Button { MinimumSize = new Size(0, 34), Font = SystemFonts.Bold() };
        private readonly ProgressBar _renderProgress = new ProgressBar { MinValue = 0, MaxValue = 100, Visible = false };
        private readonly Label _renderStatus = new Label { Wrap = WrapMode.Word, TextColor = Muted };

        // 3D object
        private readonly RadioButtonList _objMode = new RadioButtonList { Orientation = Orientation.Horizontal, Spacing = new Size(12, 0) };
        private readonly TextBox _objPrompt = new TextBox { PlaceholderText = "e.g. a mid-century lounge chair" };
        private readonly FilePicker _objImage = new FilePicker { FileAction = Eto.FileAction.OpenFile };
        private readonly Button _objButton = new Button { MinimumSize = new Size(0, 34), Font = SystemFonts.Bold() };
        private readonly ProgressBar _objProgress = new ProgressBar { MinValue = 0, MaxValue = 100, Visible = false };
        private readonly Label _objStatus = new Label { Wrap = WrapMode.Word, TextColor = Muted };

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

            _category.SelectedKeyChanged += (s, e) => { FillStyles("no style"); UpdateEnabled(); };
            _renderType.SelectedKeyChanged += (s, e) => UpdateEnabled();
            _objMode.SelectedKeyChanged += (s, e) => UpdateEnabled();
            _renderButton.Click += async (s, e) => await OnRenderAsync();
            _objButton.Click += async (s, e) => await OnObjectAsync();
            UpdateButtonTexts();

            Content = new Scrollable
            {
                Border = BorderType.None,
                ExpandContentWidth = true,
                Content = new StackLayout
                {
                    Padding = new Padding(12, 12, 12, 16),
                    Spacing = 14,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Items =
                    {
                        Header(),
                        Card(_accountBox),
                        SectionTitle("Render", "Turn the active viewport into a photorealistic image."),
                        RenderLayout(),
                        Divider(),
                        SectionTitle("3D object", "Generate a 3D model from a description or a photo."),
                        ObjectLayout(),
                        Divider(),
                        Footer(),
                    },
                },
            };
            BuildAccount();
            UpdateEnabled();
            _ = LoadCostsAsync();
        }

        // ------------------------------------------------------------------ layout helpers

        private static Control Header()
        {
            var logo = Icons.Logo();
            var text = new StackLayout
            {
                Spacing = 0,
                Items =
                {
                    new Label { Text = "QUVIAI", Font = SystemFonts.Bold(14) },
                    new Label { Text = "AI renders from your Rhino viewport", TextColor = Muted, Font = SystemFonts.Default(8.5f), Wrap = WrapMode.Word },
                },
            };
            if (logo == null) return text;
            return new StackLayout
            {
                Orientation = Orientation.Horizontal, Spacing = 10, VerticalContentAlignment = VerticalAlignment.Center,
                Items = { new ImageView { Image = logo, Size = new Size(32, 32) }, text },
            };
        }

        private static Control Card(Control body) => new Panel
        {
            Padding = new Padding(12),
            BackgroundColor = CardBack,
            Content = body,
        };

        /// <summary>Primary action look (brand green); greyed out while disabled.</summary>
        private static void StylePrimary(Button b)
        {
            b.BackgroundColor = b.Enabled ? Brand : DisabledBack;
            b.TextColor = b.Enabled ? BrandInk : Muted;
        }

        private static Control SectionTitle(string title, string subtitle) => new StackLayout
        {
            Spacing = 2,
            Items =
            {
                new Label { Text = title, Font = SystemFonts.Bold(11) },
                new Label { Text = subtitle, TextColor = Muted, Font = SystemFonts.Default(8.5f), Wrap = WrapMode.Word },
            },
        };

        private static Control Divider() => new Panel { Height = 1, BackgroundColor = Color.FromArgb(128, 128, 128, 60) };

        private static Control Row(string label, Control c) => new TableLayout
        {
            Spacing = new Size(8, 0),
            Rows = { new TableRow(new TableCell(new Label { Text = label, Width = 84, VerticalAlignment = VerticalAlignment.Center }), new TableCell(c, true)) },
        };

        private static LinkButton Link(string text, string url)
        {
            var l = new LinkButton { Text = text };
            l.Click += (s, e) => GoogleLogin.OpenBrowser(url);
            return l;
        }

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
                new Label { Text = "Prompt (optional)", TextColor = Muted },
                _prompt,
                new Panel { Height = 2 },
                _renderButton,
                _renderProgress,
                _renderStatus,
            },
        };

        private Control ObjectLayout() => new StackLayout
        {
            Spacing = 6,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items = { _objMode, _objPrompt, _objImage, new Panel { Height = 2 }, _objButton, _objProgress, _objStatus },
        };

        private static Control Footer() => new StackLayout
        {
            Spacing = 6,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                new StackLayout
                {
                    Orientation = Orientation.Horizontal, Spacing = 12,
                    Items = { Link("quvi.ai", SiteUrl), Link("Pricing", PricingUrl), Link("Support", "mailto:support@quvi.ai") },
                },
                new Label
                {
                    Text = "Rhinoceros is a registered trademark of Robert McNeel & Associates. QUVIAI is not affiliated with McNeel.",
                    Wrap = WrapMode.Word, Font = SystemFonts.Default(7.5f), TextColor = Muted,
                },
            },
        };

        private void UpdateButtonTexts()
        {
            _renderButton.Text = $"Render viewport · {_renderCost} credits";
            _objButton.Text = $"Generate 3D object · {_objectCost} credits";
        }

        private async Task LoadCostsAsync()
        {
            var costs = await QuviaiPlugIn.Instance!.Client.GetCostsAsync();
            if (costs is { } c)
            {
                _renderCost = c.Render;
                _objectCost = c.Object3D;
                UpdateButtonTexts();
            }
        }

        private void BuildAccount()
        {
            var plugin = QuviaiPlugIn.Instance!;
            _accountBox.Items.Clear();
            if (plugin.Client.IsLoggedIn)
            {
                var buy = new Button { Text = "Buy credits" };
                var refresh = new Button { Text = "↻", Width = 34, ToolTip = "Refresh credits" };
                var logout = new LinkButton { Text = "Log out" };
                buy.Click += (s, e) => GoogleLogin.OpenBrowser(PricingUrl);
                refresh.Click += async (s, e) => await RefreshCreditsAsync();
                logout.Click += (s, e) =>
                {
                    plugin.Client.Logout();
                    BuildAccount();
                    _accountStatus.Text = "Logged out.";
                    UpdateEnabled();
                };
                _accountStatus.Text = "";
                _accountBox.Items.Add(new StackLayout
                {
                    Spacing = 0,
                    Items = { new Label { Text = "Credits", TextColor = Muted, Font = SystemFonts.Default(8.5f) }, _creditsValue },
                });
                _accountBox.Items.Add(new StackLayout
                {
                    Orientation = Orientation.Horizontal, Spacing = 6, VerticalContentAlignment = VerticalAlignment.Center,
                    Items = { buy, refresh },
                });
                _accountBox.Items.Add(_accountEmail);
                _accountBox.Items.Add(_accountStatus);
                _accountBox.Items.Add(new Label
                {
                    Text = "Every render is also saved to your QUVIAI library. Open it on quvi.ai to edit details, change materials, "
                         + "upscale, turn renders into videos and more.",
                    Wrap = WrapMode.Word, TextColor = Muted, Font = SystemFonts.Default(8.5f),
                });
                _accountBox.Items.Add(Link("Open my library on quvi.ai →", LibraryUrl));
                _accountBox.Items.Add(logout);
                _creditsValue.Text = "…";
                _ = RefreshCreditsAsync();
            }
            else
            {
                var login = new Button { Text = "Log in", Height = 30, Font = SystemFonts.Bold(), BackgroundColor = Brand, TextColor = BrandInk };
                var google = new Button { Text = "Log in with Google", Height = 30 };
                login.Click += async (s, e) => await LoginAsync(google: false, login, google);
                google.Click += async (s, e) => await LoginAsync(google: true, login, google);
                _password.KeyDown += async (s, e) => { if (e.Key == Keys.Enter) await LoginAsync(false, login, google); };
                _accountStatus.Text = "Log in with your QUVIAI account. Renders use credits from your account.";
                _accountBox.Items.Add(new Label { Text = "Account", Font = SystemFonts.Bold(11) });
                _accountBox.Items.Add(_accountStatus);
                _accountBox.Items.Add(_email);
                _accountBox.Items.Add(_password);
                _accountBox.Items.Add(new TableLayout
                {
                    Spacing = new Size(6, 0),
                    Rows = { new TableRow(new TableCell(login, true), new TableCell(google, true)) },
                });
                _accountBox.Items.Add(Link("No account? Create one for free at quvi.ai (5 free credits a day)", SiteUrl));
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
            StylePrimary(_renderButton);
            StylePrimary(_objButton);
            const string renderHint = "Log in to render.";
            const string objectHint = "Log in to generate 3D objects.";
            if (!loggedIn)
            {
                if (_renderCts == null) SetStatus(_renderStatus, renderHint);
                if (_objCts == null) SetStatus(_objStatus, objectHint);
            }
            else
            {
                if (_renderCts == null && _renderStatus.Text == renderHint) SetStatus(_renderStatus, "");
                if (_objCts == null && _objStatus.Text == objectHint) SetStatus(_objStatus, "");
            }
        }

        private static void SetStatus(Label label, string text, bool error = false, bool success = false)
        {
            label.Text = text;
            label.TextColor = error ? ErrorColor : success ? Accent : Muted;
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
                    SetStatus(_accountStatus, "Your browser opened. Finish the Google login there…");
                    await GoogleLogin.LoginAsync(client, CancellationToken.None);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrEmpty(_password.Text))
                    {
                        SetStatus(_accountStatus, "Enter your email and password.", error: true);
                        return;
                    }
                    SetStatus(_accountStatus, "Logging in…");
                    await client.LoginAsync(_email.Text.Trim(), _password.Text);
                }
                _password.Text = "";
                BuildAccount();
                UpdateEnabled();
            }
            catch (Exception ex)
            {
                SetStatus(_accountStatus, Friendly(ex), error: true);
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
                var (email, credits) = await client.GetAccountAsync();
                _creditsValue.Text = credits >= 0 ? credits.ToString() : "–";
                _accountEmail.Text = string.IsNullOrEmpty(email) ? "" : "Logged in as " + email;
            }
            catch (QuviAuthException)
            {
                client.Logout();
                BuildAccount();
                UpdateEnabled();
                SetStatus(_accountStatus, "Your session expired. Please log in again.", error: true);
            }
            catch (Exception ex)
            {
                _creditsValue.Text = "–";
                SetStatus(_accountStatus, Friendly(ex), error: true);
            }
        }

        // ------------------------------------------------------------------ render

        private async Task OnRenderAsync()
        {
            var plugin = QuviaiPlugIn.Instance!;
            var doc = RhinoDoc.ActiveDoc;
            if (doc == null) { SetStatus(_renderStatus, "Open a document first.", error: true); return; }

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
                SetStatus(_renderStatus, "Viewport capture failed: " + ex.Message, error: true);
                return;
            }

            _renderCts = new CancellationTokenSource();
            UpdateEnabled();
            _renderProgress.Visible = true;
            _renderProgress.Indeterminate = true;
            SetStatus(_renderStatus, $"Sending the “{viewName}” view…");
            try
            {
                var client = plugin.Client;
                var taskId = await client.SubmitRenderAsync(request, _renderCts.Token);
                var progress = new Progress<TaskProgress>(p => ShowProgress(_renderProgress, _renderStatus, p, "Rendering"));
                var result = await client.WaitAsync(taskId, progress, RenderTimeout, _renderCts.Token);
                var output = QuviClient.FirstOutput(result) ?? throw new QuviException("The render finished but returned no image.");
                var bytes = await client.GetOutputBytesAsync(output, _renderCts.Token);
                var path = Output.Save(bytes, "render", viewName);
                SetStatus(_renderStatus, "Done. Saved to " + path + " and to your QUVIAI library.", success: true);
                new ResultWindow(bytes, path, request.Prompt, LibraryUrl).Show();
                _ = RefreshCreditsAsync();
            }
            catch (Exception ex)
            {
                SetStatus(_renderStatus, Friendly(ex), error: true);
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
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) { SetStatus(_objStatus, "Choose an image file first.", error: true); return; }
                image = Convert.ToBase64String(File.ReadAllBytes(file));
            }
            else
            {
                prompt = (_objPrompt.Text ?? "").Trim();
                if (prompt.Length == 0) { SetStatus(_objStatus, "Describe the object first.", error: true); return; }
            }

            _objCts = new CancellationTokenSource();
            UpdateEnabled();
            _objProgress.Visible = true;
            _objProgress.Indeterminate = true;
            SetStatus(_objStatus, "Submitting…");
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
                var imported = doc != null && Placement.ImportOnGround(doc, path);
                SetStatus(_objStatus, imported
                    ? "Done. Added to your model and selected. Also saved to " + path + "."
                    : "Done. Saved to " + path + ". Use File > Import to add it to your model.", success: true);
                _ = RefreshCreditsAsync();
            }
            catch (Exception ex)
            {
                SetStatus(_objStatus, Friendly(ex), error: true);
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
            SetStatus(label, p.Status switch
            {
                "queued" or "pending" or "waiting" when p.QueuePosition > 0 => $"In queue (position {p.QueuePosition})…",
                "queued" or "pending" or "waiting" => "In queue…",
                _ => $"{verb}…" + (string.IsNullOrEmpty(p.Eta) || p.Eta == "Completed" ? "" : $" about {p.Eta} left"),
            });
        }

        private static string Friendly(Exception ex) => ex switch
        {
            QuviException q => q.Message,
            OperationCanceledException => "Cancelled.",
            _ => "Something went wrong: " + ex.Message,
        };
    }
}
