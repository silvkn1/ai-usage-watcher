using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ClaudeUsageWidget
{
    internal class SetupWizardForm : Form
    {
        private static readonly string[] Edges = { "top", "top-left", "top-right", "bottom", "bottom-left", "bottom-right", "left", "right" };
        private static readonly string[] Backdrops = { "acrylic", "mica", "mica-alt", "solid" };

        private readonly AppConfig _cfg;
        private readonly string _initialLang = L.Lang;
        private readonly List<Font> _fonts = new List<Font>();
        private Font _btnFont;
        private int _step = 0;

        private Font MakeFont(string family, float size, FontStyle style = FontStyle.Regular)
        {
            Font f = new Font(family, size, style);
            _fonts.Add(f);
            return f;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                for (int i = 0; i < _fonts.Count; i++)
                    try { _fonts[i].Dispose(); } catch { }
                _fonts.Clear();
                _btnFont = null;
            }
        }

        // Root layout
        private readonly TableLayoutPanel _rootTable = new TableLayoutPanel();

        // Header controls
        private readonly Panel _headerPanel = new Panel();
        private readonly Label _titleLabel = new Label();
        private readonly Label _subtitleLabel = new Label();
        private readonly Label _stepPill1 = new Label();
        private readonly Label _stepPill2 = new Label();
        private readonly Label _stepPill3 = new Label();

        // Main panels for the 3 steps
        private readonly Panel _body = new Panel();
        private readonly Panel _page1 = new Panel();
        private readonly Panel _page2 = new Panel();
        private readonly Panel _page3 = new Panel();

        // Footer buttons
        private readonly Panel _footer = new Panel();
        private readonly Button _btnSkip = new Button();
        private readonly Button _btnBack = new Button();
        private readonly Button _btnNext = new Button();

        internal Panel HeaderPanel { get { return _headerPanel; } }
        internal Panel BodyPanel { get { return _body; } }
        internal Panel FooterPanel { get { return _footer; } }
        internal Button NextButton { get { return _btnNext; } }

        // Step 1 controls (AI Providers & Language)
        private readonly ComboBox _cboLang = new ComboBox();
        private readonly List<string> _langCodes = new List<string>();
        private readonly CheckBox _chkClaude = new CheckBox();
        private readonly Label _lblClaudeStatus = new Label();
        private readonly Label _lblClaudeDesc = new Label();
        private readonly CheckBox _chkGemini = new CheckBox();
        private readonly Label _lblGeminiStatus = new Label();
        private readonly Label _lblGeminiDesc = new Label();
        private readonly CheckBox _chkCodex = new CheckBox();
        private readonly Label _lblCodexStatus = new Label();
        private readonly Label _lblCodexDesc = new Label();
        private readonly CheckBox _chkGeminiCli = new CheckBox();
        private readonly Label _lblGeminiCliStatus = new Label();
        private readonly Label _lblGeminiCliDesc = new Label();
        private readonly CheckBox _chkOpenCode = new CheckBox();
        private readonly Label _lblOpenCodeStatus = new Label();
        private readonly Label _lblOpenCodeDesc = new Label();
        private readonly CheckBox _chkOllama = new CheckBox();
        private readonly Label _lblOllamaStatus = new Label();
        private readonly Label _lblOllamaDesc = new Label();
        private readonly Label _lblOllamaPort = new Label();
        private readonly NumericUpDown _numOllamaPort = new NumericUpDown();
        private readonly Label _lblLang = new Label();

        // Step 2 controls (Theme, Backdrop & Placement)
        private readonly Label _lblTheme = new Label();
        private readonly ComboBox _cboTheme = new ComboBox();
        private readonly Label _lblBackdrop = new Label();
        private readonly ComboBox _cboBackdrop = new ComboBox();
        private readonly Label _lblCardLayout = new Label();
        private readonly ComboBox _cboCardLayout = new ComboBox();
        private readonly CheckBox _chkDock = new CheckBox();
        private readonly Label _lblEdge = new Label();
        private readonly ComboBox _cboEdge = new ComboBox();
        private readonly Label _lblMode = new Label();
        private readonly RadioButton _rbDualCards = new RadioButton();
        private readonly RadioButton _rbPill = new RadioButton();

        // Step 3 controls (Integrations & Quick Start)
        private readonly CheckBox _chkAutostart = new CheckBox();
        private readonly CheckBox _chkCompanion = new CheckBox();
        private readonly Label _lblCompanionDesc = new Label();
        private readonly CheckBox _chkCurrency = new CheckBox();
        private readonly Panel _tipsCard = new Panel();
        private readonly Label _lblTipsTitle = new Label();
        private readonly Label _lblTip1 = new Label();
        private readonly Label _lblTip2 = new Label();
        private readonly Label _lblTip3 = new Label();
        private readonly Label _lblTip4 = new Label();

        public SetupWizardForm(AppConfig cfg)
        {
            _cfg = cfg;
            Text = L.T("wizard.title");
            try { Icon ic = AppIcon.Get(); if (ic != null) Icon = ic; } catch { }
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = MakeFont("Segoe UI", 9f);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int wizW = Math.Min(620, Math.Max(460, wa.Width - 40));
            int wizH = Math.Min(590, Math.Max(420, wa.Height - 60));
            ClientSize = new Size(wizW, wizH);
            MinimumSize = new Size(Math.Min(580, wizW), Math.Min(540, wizH));
            DoubleBuffered = true;

            SuspendLayout();
            _rootTable.Dock = DockStyle.Fill;
            _rootTable.ColumnCount = 1;
            _rootTable.RowCount = 3;
            _rootTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _rootTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 56f));
            _rootTable.Margin = new Padding(0);
            _rootTable.Padding = new Padding(0);

            BuildHeader();
            BuildFooter();
            BuildBody();

            _rootTable.Controls.Add(_headerPanel, 0, 0);
            _rootTable.Controls.Add(_body, 0, 1);
            _rootTable.Controls.Add(_footer, 0, 2);
            Controls.Add(_rootTable);

            BuildPage1();
            BuildPage2();
            BuildPage3();

            AcceptButton = _btnNext;
            CancelButton = _btnSkip;
            ResumeLayout(true);
            ApplyTheme();
            GoToStep(0);
        }

        private void BuildHeader()
        {
            _headerPanel.Dock = DockStyle.Fill;
            _headerPanel.AutoSize = true;
            _headerPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _headerPanel.Margin = new Padding(0);
            _headerPanel.Padding = new Padding(24, 16, 24, 12);
            _headerPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Palette.Border, 1f))
                    e.Graphics.DrawLine(p, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
            };

            TableLayoutPanel tHeader = new TableLayoutPanel();
            tHeader.ColumnCount = 1;
            tHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tHeader.AutoSize = true;
            tHeader.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tHeader.Dock = DockStyle.Top;
            tHeader.Margin = new Padding(0);
            tHeader.Padding = new Padding(0);

            _titleLabel.Text = L.T("wizard.welcome");
            _titleLabel.Font = MakeFont("Segoe UI Semibold", 13f, FontStyle.Bold);
            _titleLabel.AutoSize = true;
            _titleLabel.UseMnemonic = false;
            _titleLabel.Margin = new Padding(0, 0, 0, 4);

            _subtitleLabel.Text = L.T("wizard.welcome.sub");
            _subtitleLabel.Font = MakeFont("Segoe UI", 8.5f);
            _subtitleLabel.AutoSize = true;
            _subtitleLabel.UseMnemonic = false;
            _subtitleLabel.MaximumSize = new Size(560, 0);
            _subtitleLabel.Margin = new Padding(0, 0, 0, 10);

            FlowLayoutPanel pills = new FlowLayoutPanel();
            pills.FlowDirection = FlowDirection.LeftToRight;
            pills.AutoSize = true;
            pills.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            pills.Margin = new Padding(0, 2, 0, 2);

            InitPill(_stepPill1, L.T("wizard.step1"));
            InitPill(_stepPill2, L.T("wizard.step2"));
            InitPill(_stepPill3, L.T("wizard.step3"));
            pills.Controls.Add(_stepPill1);
            pills.Controls.Add(_stepPill2);
            pills.Controls.Add(_stepPill3);

            tHeader.Controls.Add(_titleLabel);
            tHeader.Controls.Add(_subtitleLabel);
            tHeader.Controls.Add(pills);

            _headerPanel.Controls.Add(tHeader);
        }

        private void InitPill(Label lbl, string text)
        {
            lbl.Text = text;
            lbl.Font = MakeFont("Segoe UI", 8.5f, FontStyle.Bold);
            lbl.Padding = new Padding(8, 3, 8, 3);
            lbl.Margin = new Padding(0, 0, 8, 0);
            lbl.AutoSize = true;
            lbl.UseMnemonic = false;
        }

        private void BuildFooter()
        {
            _footer.Dock = DockStyle.Fill;
            _footer.Height = 56;
            _footer.Margin = new Padding(0);
            _footer.Padding = new Padding(20, 11, 20, 11);
            _footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Palette.Border, 1f))
                    e.Graphics.DrawLine(p, 0, 0, _footer.Width, 0);
            };

            _btnSkip.Text = L.T("wizard.btn.skip");
            _btnSkip.AutoSize = true;
            _btnSkip.UseMnemonic = false;
            _btnSkip.Dock = DockStyle.Left;
            _btnSkip.Click += delegate { SkipWizard(); };

            FlowLayoutPanel rightButtons = new FlowLayoutPanel();
            rightButtons.FlowDirection = FlowDirection.RightToLeft;
            rightButtons.AutoSize = true;
            rightButtons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rightButtons.Dock = DockStyle.Right;

            _btnNext.Text = L.T("wizard.btn.next");
            _btnNext.AutoSize = true;
            _btnNext.UseMnemonic = false;
            _btnNext.Margin = new Padding(6, 0, 0, 0);
            _btnNext.Click += delegate
            {
                if (_step < 2) GoToStep(_step + 1);
                else FinishAndSave();
            };

            _btnBack.Text = L.T("wizard.btn.back");
            _btnBack.AutoSize = true;
            _btnBack.UseMnemonic = false;
            _btnBack.Margin = new Padding(6, 0, 0, 0);
            _btnBack.Click += delegate { if (_step > 0) GoToStep(_step - 1); };

            rightButtons.Controls.Add(_btnNext);
            rightButtons.Controls.Add(_btnBack);

            _footer.Controls.Add(_btnSkip);
            _footer.Controls.Add(rightButtons);
        }

        private void BuildBody()
        {
            _body.Dock = DockStyle.Fill;
            _body.Margin = new Padding(0);
            _body.Padding = new Padding(24, 16, 24, 16);

            _page1.Dock = DockStyle.Fill;
            _page1.AutoScroll = true;
            _page1.Margin = new Padding(0);
            _page2.Dock = DockStyle.Fill;
            _page2.AutoScroll = true;
            _page2.Margin = new Padding(0);
            _page3.Dock = DockStyle.Fill;
            _page3.AutoScroll = true;
            _page3.Margin = new Padding(0);

            _body.Controls.Add(_page1);
            _body.Controls.Add(_page2);
            _body.Controls.Add(_page3);
        }

        private void BuildPage1()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 1;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.Dock = DockStyle.Top;
            t.Padding = new Padding(0, 0, 12, 0);

            // Language Row
            FlowLayoutPanel langRow = new FlowLayoutPanel();
            langRow.FlowDirection = FlowDirection.LeftToRight;
            langRow.AutoSize = true;
            langRow.Margin = new Padding(0, 0, 0, 12);

            _lblLang.Text = L.T("set.language");
            _lblLang.Font = MakeFont("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            _lblLang.AutoSize = true;
            _lblLang.UseMnemonic = false;
            _lblLang.Margin = new Padding(0, 4, 12, 0);
            langRow.Controls.Add(_lblLang);

            _cboLang.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboLang.Width = 200;
            _cboLang.Items.Add("English"); _langCodes.Add("en");
            _cboLang.Items.Add("Bahasa Indonesia"); _langCodes.Add("id");
            foreach (LangPackInfo p in LangPacks.Discover()) { _cboLang.Items.Add(p.Name); _langCodes.Add(p.Code); }
            int li = _langCodes.IndexOf(_cfg.Language);
            _cboLang.SelectedIndex = li >= 0 ? li : 0;
            _cboLang.SelectedIndexChanged += delegate
            {
                if (_cboLang.SelectedIndex >= 0 && _cboLang.SelectedIndex < _langCodes.Count)
                {
                    string chosen = _langCodes[_cboLang.SelectedIndex];
                    L.Set(chosen);
                    UpdateAllTexts();
                }
            };
            langRow.Controls.Add(_cboLang);
            t.Controls.Add(langRow);

            // Divider
            Label div = new Label();
            div.BorderStyle = BorderStyle.Fixed3D;
            div.Height = 2;
            div.Dock = DockStyle.Top;
            div.Margin = new Padding(0, 0, 0, 14);
            t.Controls.Add(div);

            // Detection logic
            bool claudeFound = Directory.Exists(Paths.ProjectsDir);
            bool geminiFound = Directory.Exists(Paths.AntigravityBrainDir);
            bool codexFound = Directory.Exists(Paths.CodexSessionsDir);
            bool geminiCliFound = Directory.Exists(Paths.GeminiCliTmpDir);
            bool openCodeFound = Directory.Exists(Paths.OpenCodeDataDir);

            // Provider 1: Claude Code
            t.Controls.Add(BuildProviderCard(
                _chkClaude, L.T("wizard.claude.title"), _cfg.ScanClaude || claudeFound,
                _lblClaudeStatus, claudeFound ? L.T("wizard.detected") : L.T("wizard.notdetected"), claudeFound,
                _lblClaudeDesc, L.T("wizard.claude.desc")
            ));

            // Provider 2: Google Antigravity
            t.Controls.Add(BuildProviderCard(
                _chkGemini, L.T("wizard.gemini.title"), _cfg.ScanGemini || geminiFound,
                _lblGeminiStatus, geminiFound ? L.T("wizard.detected") : L.T("wizard.notdetected"), geminiFound,
                _lblGeminiDesc, L.T("wizard.gemini.desc")
            ));

            // Provider 3: OpenAI Codex CLI
            t.Controls.Add(BuildProviderCard(
                _chkCodex, L.T("wizard.codex.title"), _cfg.ScanCodex || codexFound,
                _lblCodexStatus, codexFound ? L.T("wizard.detected") : L.T("wizard.notdetected"), codexFound,
                _lblCodexDesc, L.T("wizard.codex.desc")
            ));

            // Provider 4: Gemini CLI
            t.Controls.Add(BuildProviderCard(
                _chkGeminiCli, L.T("wizard.geminicli.title"), _cfg.ScanGeminiCli || geminiCliFound,
                _lblGeminiCliStatus, geminiCliFound ? L.T("wizard.detected") : L.T("wizard.notdetected"), geminiCliFound,
                _lblGeminiCliDesc, L.T("wizard.geminicli.desc")
            ));

            // Provider 5: OpenCode
            t.Controls.Add(BuildProviderCard(
                _chkOpenCode, L.T("wizard.opencode.title"), _cfg.ScanOpenCode || openCodeFound,
                _lblOpenCodeStatus, openCodeFound ? L.T("wizard.detected") : L.T("wizard.notdetected"), openCodeFound,
                _lblOpenCodeDesc, L.T("wizard.opencode.desc")
            ));

            // Provider 4: Ollama
            Panel ollamaCard = BuildProviderCard(
                _chkOllama, L.T("wizard.ollama.title"), _cfg.OllamaEnabled,
                _lblOllamaStatus, "Port " + _cfg.OllamaPort, false,
                _lblOllamaDesc, L.T("wizard.ollama.desc")
            );
            FlowLayoutPanel portRow = new FlowLayoutPanel();
            portRow.FlowDirection = FlowDirection.LeftToRight;
            portRow.AutoSize = true;
            portRow.WrapContents = false;
            portRow.Dock = DockStyle.Top;
            portRow.Margin = new Padding(0);
            portRow.Padding = new Padding(22, 6, 0, 0);
            _lblOllamaPort.Text = "Port:";
            _lblOllamaPort.Font = MakeFont("Segoe UI", 8.5f);
            _lblOllamaPort.ForeColor = Palette.Dim;
            _lblOllamaPort.AutoSize = true;
            _lblOllamaPort.UseMnemonic = false;
            _lblOllamaPort.Margin = new Padding(0, 4, 8, 0);
            _numOllamaPort.Minimum = 1;
            _numOllamaPort.Maximum = 65535;
            _numOllamaPort.Value = Math.Max(1, Math.Min(65535, _cfg.OllamaPort));
            _numOllamaPort.Width = 76;
            _numOllamaPort.BackColor = Palette.Bg;
            _numOllamaPort.ForeColor = Palette.Text;
            _numOllamaPort.BorderStyle = BorderStyle.FixedSingle;
            _numOllamaPort.Enabled = _chkOllama.Checked;
            _chkOllama.CheckedChanged += delegate { _numOllamaPort.Enabled = _chkOllama.Checked; };
            _numOllamaPort.ValueChanged += delegate { _lblOllamaStatus.Text = "Port " + (int)_numOllamaPort.Value; };
            portRow.Controls.Add(_lblOllamaPort);
            portRow.Controls.Add(_numOllamaPort);
            Control cardContainer = _lblOllamaDesc.Parent ?? ollamaCard;
            cardContainer.Controls.Add(portRow);
            cardContainer.Controls.SetChildIndex(portRow, 0);
            t.Controls.Add(ollamaCard);

            _page1.Controls.Add(t);
        }

        private Panel BuildProviderCard(CheckBox chk, string title, bool isChecked, Label lblStatus, string statusText, bool isDetected, Label lblDesc, string descText)
        {
            Panel card = new Panel();
            card.AutoSize = true;
            card.Dock = DockStyle.Top;
            card.Margin = new Padding(0, 0, 0, 14);

            FlowLayoutPanel topRow = new FlowLayoutPanel();
            topRow.FlowDirection = FlowDirection.LeftToRight;
            topRow.AutoSize = true;
            topRow.Dock = DockStyle.Top;

            chk.Text = title;
            chk.Font = MakeFont("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            chk.AutoSize = true;
            chk.Checked = isChecked;
            chk.UseMnemonic = false;
            chk.Margin = new Padding(0, 0, 10, 0);
            topRow.Controls.Add(chk);

            lblStatus.Text = statusText;
            lblStatus.Font = MakeFont("Segoe UI", 8.5f, FontStyle.Regular);
            lblStatus.ForeColor = isDetected ? Palette.Green : Palette.Dim;
            lblStatus.AutoSize = true;
            lblStatus.UseMnemonic = false;
            lblStatus.Margin = new Padding(0, 2, 0, 0);
            topRow.Controls.Add(lblStatus);

            lblDesc.Text = descText;
            lblDesc.ForeColor = Palette.Dim;
            lblDesc.Font = MakeFont("Segoe UI", 8.5f);
            lblDesc.AutoSize = true;
            lblDesc.UseMnemonic = false;
            lblDesc.MaximumSize = new Size(540, 0);
            lblDesc.Margin = new Padding(22, 3, 0, 0);
            lblDesc.Dock = DockStyle.Top;

            card.Controls.Add(lblDesc);
            card.Controls.Add(topRow);
            return card;
        }

        private void BuildPage2()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2;
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.Dock = DockStyle.Top;
            t.Padding = new Padding(0, 0, 12, 0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            // Theme row
            _lblTheme.Text = L.T("wizard.theme");
            _lblTheme.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _lblTheme.AutoSize = true;
            _lblTheme.UseMnemonic = false;
            _lblTheme.Anchor = AnchorStyles.Left;
            t.Controls.Add(_lblTheme, 0, 0);

            _cboTheme.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboTheme.Width = 220;
            _cboTheme.Items.Add(L.T("set.theme.dark"));
            _cboTheme.Items.Add(L.T("set.theme.light"));
            _cboTheme.Items.Add(L.T("set.theme.system"));
            _cboTheme.SelectedIndex = _cfg.Theme == "light" ? 1 : (_cfg.Theme == "system" ? 2 : 0);
            _cboTheme.Margin = new Padding(0, 4, 0, 8);
            t.Controls.Add(_cboTheme, 1, 0);

            // Backdrop row
            _lblBackdrop.Text = L.T("wizard.backdrop");
            _lblBackdrop.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _lblBackdrop.AutoSize = true;
            _lblBackdrop.UseMnemonic = false;
            _lblBackdrop.Anchor = AnchorStyles.Left;
            t.Controls.Add(_lblBackdrop, 0, 1);

            _cboBackdrop.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboBackdrop.Width = 220;
            _cboBackdrop.Items.Add(L.T("backdrop.acrylic"));
            _cboBackdrop.Items.Add(L.T("backdrop.mica"));
            _cboBackdrop.Items.Add(L.T("backdrop.mica_alt"));
            _cboBackdrop.Items.Add(L.T("backdrop.solid"));
            int bi = Array.IndexOf(Backdrops, _cfg.Backdrop);
            _cboBackdrop.SelectedIndex = bi >= 0 ? bi : 0;
            _cboBackdrop.Margin = new Padding(0, 4, 0, 14);
            t.Controls.Add(_cboBackdrop, 1, 1);

            // Divider row
            Label div = new Label();
            div.BorderStyle = BorderStyle.Fixed3D;
            div.Height = 2;
            div.Dock = DockStyle.Top;
            div.Margin = new Padding(0, 4, 0, 14);
            t.Controls.Add(div, 0, 2);
            t.SetColumnSpan(div, 2);

            // Dock Checkbox row
            _chkDock.Text = L.T("wizard.dock.enable");
            _chkDock.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _chkDock.AutoSize = true;
            _chkDock.UseMnemonic = false;
            _chkDock.Checked = _cfg.DockTop;
            _chkDock.Margin = new Padding(0, 0, 0, 8);
            t.Controls.Add(_chkDock, 0, 3);
            t.SetColumnSpan(_chkDock, 2);

            // Dock Position row
            _lblEdge.Text = L.T("wizard.dock.pos");
            _lblEdge.AutoSize = true;
            _lblEdge.UseMnemonic = false;
            _lblEdge.Anchor = AnchorStyles.Left;
            _lblEdge.Margin = new Padding(22, 0, 0, 0);
            t.Controls.Add(_lblEdge, 0, 4);

            _cboEdge.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboEdge.Width = 220;
            _cboEdge.Items.Add(L.T("edge.top"));
            _cboEdge.Items.Add(L.T("edge.top_left"));
            _cboEdge.Items.Add(L.T("edge.top_right"));
            _cboEdge.Items.Add(L.T("edge.bottom"));
            _cboEdge.Items.Add(L.T("edge.bottom_left"));
            _cboEdge.Items.Add(L.T("edge.bottom_right"));
            _cboEdge.Items.Add(L.T("edge.left"));
            _cboEdge.Items.Add(L.T("edge.right"));
            int ei = Array.IndexOf(Edges, _cfg.DockEdge);
            _cboEdge.SelectedIndex = ei >= 0 ? ei : 0;
            _cboEdge.Margin = new Padding(0, 2, 0, 16);
            t.Controls.Add(_cboEdge, 1, 4);

            // View Mode row
            _lblMode.Text = L.T("wizard.view.mode");
            _lblMode.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _lblMode.AutoSize = true;
            _lblMode.UseMnemonic = false;
            _lblMode.Margin = new Padding(0, 0, 0, 6);
            t.Controls.Add(_lblMode, 0, 5);
            t.SetColumnSpan(_lblMode, 2);

            _rbDualCards.Text = L.T("wizard.view.dual");
            _rbDualCards.AutoSize = true;
            _rbDualCards.UseMnemonic = false;
            _rbDualCards.Checked = !_cfg.Compact;
            _rbDualCards.Margin = new Padding(22, 0, 0, 4);
            t.Controls.Add(_rbDualCards, 0, 6);
            t.SetColumnSpan(_rbDualCards, 2);

            _rbPill.Text = L.T("wizard.view.pill");
            _rbPill.AutoSize = true;
            _rbPill.UseMnemonic = false;
            _rbPill.Checked = _cfg.Compact;
            _rbPill.Margin = new Padding(22, 0, 0, 12);
            t.Controls.Add(_rbPill, 0, 7);
            t.SetColumnSpan(_rbPill, 2);

            _lblCardLayout.Text = L.T("wizard.cardlayout");
            _lblCardLayout.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _lblCardLayout.AutoSize = true;
            _lblCardLayout.UseMnemonic = false;
            _lblCardLayout.Anchor = AnchorStyles.Left;
            t.Controls.Add(_lblCardLayout, 0, 8);

            _cboCardLayout.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboCardLayout.Width = 220;
            _cboCardLayout.Items.Add(L.T("set.cardlayout.auto"));
            _cboCardLayout.Items.Add(L.T("set.cardlayout.2col"));
            _cboCardLayout.Items.Add(L.T("set.cardlayout.3col"));
            _cboCardLayout.SelectedIndex = _cfg.CardLayout == "3col" ? 2 : (_cfg.CardLayout == "2col" ? 1 : 0);
            t.Controls.Add(_cboCardLayout, 1, 8);

            _page2.Controls.Add(t);
        }

        private void BuildPage3()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 1;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.Dock = DockStyle.Top;
            t.Padding = new Padding(0, 0, 12, 0);

            // Autostart
            _chkAutostart.Text = L.T("wizard.autostart");
            _chkAutostart.Font = MakeFont("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            _chkAutostart.AutoSize = true;
            _chkAutostart.UseMnemonic = false;
            if (Paths.Portable)
            {
                _chkAutostart.Checked = false;
                _chkAutostart.Enabled = false;
            }
            else
            {
                _chkAutostart.Checked = true;
                try { _chkAutostart.Checked = Autostart.IsEnabled; } catch { }
            }
            _chkAutostart.Margin = new Padding(0, 0, 0, 10);
            t.Controls.Add(_chkAutostart);

            // Companion
            _chkCompanion.Text = L.T("wizard.companion");
            _chkCompanion.Font = MakeFont("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            _chkCompanion.AutoSize = true;
            _chkCompanion.UseMnemonic = false;
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            bool hasIde = Directory.Exists(Path.Combine(userProfile, ".vscode")) ||
                Directory.Exists(Path.Combine(userProfile, ".cursor")) ||
                Directory.Exists(Path.Combine(userProfile, ".antigravity")) ||
                Directory.Exists(Path.Combine(userProfile, ".windsurf"));
            _chkCompanion.Checked = hasIde;
            _chkCompanion.Margin = new Padding(0, 0, 0, 2);
            t.Controls.Add(_chkCompanion);

            _lblCompanionDesc.Text = L.T("wizard.companion.desc");
            _lblCompanionDesc.ForeColor = Palette.Dim;
            _lblCompanionDesc.Font = MakeFont("Segoe UI", 8.5f);
            _lblCompanionDesc.AutoSize = true;
            _lblCompanionDesc.UseMnemonic = false;
            _lblCompanionDesc.MaximumSize = new Size(540, 0);
            _lblCompanionDesc.Margin = new Padding(22, 0, 0, 12);
            t.Controls.Add(_lblCompanionDesc);

            // Currency
            _chkCurrency.Text = L.T("wizard.currency");
            _chkCurrency.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _chkCurrency.AutoSize = true;
            _chkCurrency.UseMnemonic = false;
            _chkCurrency.Checked = _cfg.CurrencyCustomEnabled || string.Equals(_cfg.Language, "id", StringComparison.OrdinalIgnoreCase);
            _chkCurrency.Margin = new Padding(0, 0, 0, 16);
            t.Controls.Add(_chkCurrency);

            // Tips Card
            _tipsCard.AutoSize = true;
            _tipsCard.Dock = DockStyle.Fill;
            _tipsCard.Padding = new Padding(14, 10, 14, 10);
            _tipsCard.Margin = new Padding(0, 0, 0, 8);
            _tipsCard.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Palette.Border, 1f))
                    e.Graphics.DrawRectangle(p, 0, 0, _tipsCard.Width - 1, _tipsCard.Height - 1);
            };

            TableLayoutPanel tTips = new TableLayoutPanel();
            tTips.ColumnCount = 1;
            tTips.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tTips.AutoSize = true;
            tTips.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tTips.Dock = DockStyle.Top;

            _lblTipsTitle.Text = L.T("wizard.tips.title");
            _lblTipsTitle.Font = MakeFont("Segoe UI Semibold", 9f, FontStyle.Bold);
            _lblTipsTitle.AutoSize = true;
            _lblTipsTitle.UseMnemonic = false;
            _lblTipsTitle.Margin = new Padding(0, 0, 0, 6);
            tTips.Controls.Add(_lblTipsTitle);

            InitTipLabel(_lblTip1, L.T("wizard.tip.hotkey"));
            InitTipLabel(_lblTip2, L.T("wizard.tip.hover"));
            InitTipLabel(_lblTip3, L.T("wizard.tip.doubleclick"));
            InitTipLabel(_lblTip4, L.T("wizard.tip.tray"));

            tTips.Controls.Add(_lblTip1);
            tTips.Controls.Add(_lblTip2);
            tTips.Controls.Add(_lblTip3);
            tTips.Controls.Add(_lblTip4);

            _tipsCard.Controls.Add(tTips);
            t.Controls.Add(_tipsCard);

            _page3.Controls.Add(t);
        }

        private void InitTipLabel(Label lbl, string text)
        {
            lbl.Text = text;
            lbl.Font = MakeFont("Segoe UI", 8.5f);
            lbl.ForeColor = Palette.Dim;
            lbl.AutoSize = true;
            lbl.UseMnemonic = false;
            lbl.MaximumSize = new Size(510, 0);
            lbl.Margin = new Padding(0, 0, 0, 4);
        }

        internal void GoToStep(int s)
        {
            _step = Math.Max(0, Math.Min(2, s));
            _page1.Visible = (_step == 0);
            _page2.Visible = (_step == 1);
            _page3.Visible = (_step == 2);

            _btnBack.Enabled = (_step > 0);
            _btnNext.Text = (_step == 2) ? L.T("wizard.btn.finish") : L.T("wizard.btn.next");

            UpdatePillAppearance(_stepPill1, _step == 0);
            UpdatePillAppearance(_stepPill2, _step == 1);
            UpdatePillAppearance(_stepPill3, _step == 2);
        }

        private static void RefillCombo(ComboBox cbo, params string[] items)
        {
            int sel = cbo.SelectedIndex;
            cbo.BeginUpdate();
            cbo.Items.Clear();
            for (int i = 0; i < items.Length; i++) cbo.Items.Add(items[i]);
            cbo.EndUpdate();
            if (sel >= 0 && sel < cbo.Items.Count) cbo.SelectedIndex = sel;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int maxW = Math.Max(360, wa.Width - 20);
            int maxH = Math.Max(360, wa.Height - 20);
            if (MinimumSize.Width > maxW || MinimumSize.Height > maxH)
                MinimumSize = new Size(Math.Min(MinimumSize.Width, maxW), Math.Min(MinimumSize.Height, maxH));
            if (Width > maxW || Height > maxH)
                Size = new Size(Math.Min(Width, maxW), Math.Min(Height, maxH));
        }

        private void UpdatePillAppearance(Label pill, bool active)
        {
            pill.BackColor = active ? Palette.Accent : Palette.Track;
            pill.ForeColor = active ? Color.White : Palette.Dim;
        }

        private void UpdateAllTexts()
        {
            Text = L.T("wizard.title");
            _titleLabel.Text = L.T("wizard.welcome");
            _subtitleLabel.Text = L.T("wizard.welcome.sub");
            _stepPill1.Text = L.T("wizard.step1");
            _stepPill2.Text = L.T("wizard.step2");
            _stepPill3.Text = L.T("wizard.step3");

            _lblLang.Text = L.T("set.language");

            _chkClaude.Text = L.T("wizard.claude.title");
            _lblClaudeStatus.Text = Directory.Exists(Paths.ProjectsDir) ? L.T("wizard.detected") : L.T("wizard.notdetected");
            _lblClaudeDesc.Text = L.T("wizard.claude.desc");

            _chkGemini.Text = L.T("wizard.gemini.title");
            _lblGeminiStatus.Text = Directory.Exists(Paths.AntigravityBrainDir) ? L.T("wizard.detected") : L.T("wizard.notdetected");
            _lblGeminiDesc.Text = L.T("wizard.gemini.desc");

            _chkCodex.Text = L.T("wizard.codex.title");
            _lblCodexStatus.Text = Directory.Exists(Paths.CodexSessionsDir) ? L.T("wizard.detected") : L.T("wizard.notdetected");
            _lblCodexDesc.Text = L.T("wizard.codex.desc");

            _chkGeminiCli.Text = L.T("wizard.geminicli.title");
            _lblGeminiCliStatus.Text = Directory.Exists(Paths.GeminiCliTmpDir) ? L.T("wizard.detected") : L.T("wizard.notdetected");
            _lblGeminiCliDesc.Text = L.T("wizard.geminicli.desc");

            _chkOpenCode.Text = L.T("wizard.opencode.title");
            _lblOpenCodeStatus.Text = Directory.Exists(Paths.OpenCodeDataDir) ? L.T("wizard.detected") : L.T("wizard.notdetected");
            _lblOpenCodeDesc.Text = L.T("wizard.opencode.desc");

            _chkOllama.Text = L.T("wizard.ollama.title");
            _lblOllamaStatus.Text = "Port " + (int)_numOllamaPort.Value;
            _lblOllamaDesc.Text = L.T("wizard.ollama.desc");

            _lblTheme.Text = L.T("wizard.theme");
            _lblBackdrop.Text = L.T("wizard.backdrop");
            _lblCardLayout.Text = L.T("wizard.cardlayout");
            _chkDock.Text = L.T("wizard.dock.enable");
            _lblEdge.Text = L.T("wizard.dock.pos");
            _lblMode.Text = L.T("wizard.view.mode");
            _rbDualCards.Text = L.T("wizard.view.dual");
            _rbPill.Text = L.T("wizard.view.pill");
            RefillCombo(_cboTheme, L.T("set.theme.dark"), L.T("set.theme.light"), L.T("set.theme.system"));
            RefillCombo(_cboBackdrop, L.T("backdrop.acrylic"), L.T("backdrop.mica"), L.T("backdrop.mica_alt"), L.T("backdrop.solid"));
            RefillCombo(_cboEdge, L.T("edge.top"), L.T("edge.top_left"), L.T("edge.top_right"),
                L.T("edge.bottom"), L.T("edge.bottom_left"), L.T("edge.bottom_right"), L.T("edge.left"), L.T("edge.right"));
            RefillCombo(_cboCardLayout, L.T("set.cardlayout.auto"), L.T("set.cardlayout.2col"), L.T("set.cardlayout.3col"));

            _chkAutostart.Text = L.T("wizard.autostart");
            _chkCompanion.Text = L.T("wizard.companion");
            _lblCompanionDesc.Text = L.T("wizard.companion.desc");
            _chkCurrency.Text = L.T("wizard.currency");

            _lblTipsTitle.Text = L.T("wizard.tips.title");
            _lblTip1.Text = L.T("wizard.tip.hotkey");
            _lblTip2.Text = L.T("wizard.tip.hover");
            _lblTip3.Text = L.T("wizard.tip.doubleclick");
            _lblTip4.Text = L.T("wizard.tip.tray");

            _btnSkip.Text = L.T("wizard.btn.skip");
            _btnBack.Text = L.T("wizard.btn.back");
            _btnNext.Text = (_step == 2) ? L.T("wizard.btn.finish") : L.T("wizard.btn.next");
        }

        private void ApplyTheme()
        {
            BackColor = Palette.Bg;
            ForeColor = Palette.Text;

            _rootTable.BackColor = Palette.Bg;
            _body.BackColor = Palette.Bg;
            _page1.BackColor = Palette.Bg;
            _page2.BackColor = Palette.Bg;
            _page3.BackColor = Palette.Bg;

            _headerPanel.BackColor = Palette.Surface;
            _titleLabel.ForeColor = Palette.Text;
            _subtitleLabel.ForeColor = Palette.Dim;

            _footer.BackColor = Palette.Surface;

            _tipsCard.BackColor = Palette.Surface;
            _lblTipsTitle.ForeColor = Palette.Text;
            _lblTip1.ForeColor = Palette.Dim;
            _lblTip2.ForeColor = Palette.Dim;
            _lblTip3.ForeColor = Palette.Dim;
            _lblTip4.ForeColor = Palette.Dim;

            ThemeButton(_btnSkip, false);
            ThemeButton(_btnBack, false);
            ThemeButton(_btnNext, true);

            ThemeCombo(_cboLang);
            ThemeCombo(_cboTheme);
            ThemeCombo(_cboBackdrop);
            ThemeCombo(_cboCardLayout);
            ThemeCombo(_cboEdge);
            _numOllamaPort.BackColor = Palette.Surface;
            _numOllamaPort.ForeColor = Palette.Text;

            if (IsHandleCreated) DarkUi.TitleBar(Handle, !Palette.IsLight);
            if (_page1.IsHandleCreated) DarkUi.ControlTheme(_page1.Handle, !Palette.IsLight);
            if (_page2.IsHandleCreated) DarkUi.ControlTheme(_page2.Handle, !Palette.IsLight);
            if (_page3.IsHandleCreated) DarkUi.ControlTheme(_page3.Handle, !Palette.IsLight);

            UpdatePillAppearance(_stepPill1, _step == 0);
            UpdatePillAppearance(_stepPill2, _step == 1);
            UpdatePillAppearance(_stepPill3, _step == 2);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkUi.TitleBar(Handle, !Palette.IsLight);
        }

        private static void ThemeCombo(ComboBox cb)
        {
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = Palette.Surface;
            cb.ForeColor = Palette.Text;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.OK && !string.IsNullOrEmpty(_initialLang) &&
                !string.Equals(L.Lang, _initialLang, StringComparison.OrdinalIgnoreCase))
            {
                L.Set(_initialLang);
            }
            base.OnFormClosing(e);
        }

        private void ThemeButton(Button b, bool accent)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Palette.Border;
            b.Font = _btnFont ?? (_btnFont = MakeFont("Segoe UI", 9f));
            b.Padding = new Padding(14, 5, 14, 5);
            b.Height = 32;
            if (accent)
            {
                b.BackColor = Palette.Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
            }
            else
            {
                b.BackColor = Palette.Surface;
                b.ForeColor = Palette.Text;
                b.FlatAppearance.BorderSize = 1;
            }
        }

        private void SkipWizard()
        {
            if (!string.IsNullOrEmpty(_initialLang) && !string.Equals(L.Lang, _initialLang, StringComparison.OrdinalIgnoreCase))
                L.Set(_initialLang);
            _cfg.FirstRunCompleted = true;
            _cfg.Save();
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private async void FinishAndSave()
        {
            try
            {
                _cfg.FirstRunCompleted = true;

                if (_cboLang.SelectedIndex >= 0 && _cboLang.SelectedIndex < _langCodes.Count)
                    _cfg.Language = _langCodes[_cboLang.SelectedIndex];

                _cfg.ScanClaude = _chkClaude.Checked;
                _cfg.ScanGemini = _chkGemini.Checked;
                _cfg.ScanCodex = _chkCodex.Checked;
                _cfg.ScanGeminiCli = _chkGeminiCli.Checked;
                _cfg.ScanOpenCode = _chkOpenCode.Checked;
                _cfg.OllamaEnabled = _chkOllama.Checked;
                _cfg.OllamaPort = (int)_numOllamaPort.Value;

                _cfg.Theme = _cboTheme.SelectedIndex == 1 ? "light" : (_cboTheme.SelectedIndex == 2 ? "system" : "dark");
                if (_cboBackdrop.SelectedIndex >= 0 && _cboBackdrop.SelectedIndex < Backdrops.Length)
                    _cfg.Backdrop = Backdrops[_cboBackdrop.SelectedIndex];

                _cfg.DockTop = _chkDock.Checked;
                if (_cboEdge.SelectedIndex >= 0 && _cboEdge.SelectedIndex < Edges.Length)
                    _cfg.DockEdge = Edges[_cboEdge.SelectedIndex];

                _cfg.Compact = _rbPill.Checked;
                _cfg.CardLayout = _cboCardLayout.SelectedIndex == 2 ? "3col" : (_cboCardLayout.SelectedIndex == 1 ? "2col" : "auto");

                if (_chkCurrency.Checked)
                {
                    _cfg.CurrencyCustomEnabled = true;
                    if (string.IsNullOrEmpty(_cfg.CurrencySymbol)) _cfg.CurrencySymbol = "Rp";
                    if (_cfg.CurrencyRate <= 0) _cfg.CurrencyRate = 16200;
                }
                else
                {
                    _cfg.CurrencyCustomEnabled = false;
                }

                if (!Paths.Portable)
                {
                    try
                    {
                        if (Autostart.IsEnabled != _chkAutostart.Checked)
                            Autostart.Set(_chkAutostart.Checked);
                    }
                    catch (Exception ex)
                    {
                        Log.Write("wizard.autostart", ex);
                    }
                }

                if (_chkCompanion.Checked)
                {
                    _btnNext.Enabled = false;
                    _btnBack.Enabled = false;
                    _btnSkip.Enabled = false;
                    string compErr = null;
                    bool compOk = false;
                    try
                    {
                        compOk = await System.Threading.Tasks.Task.Run(delegate
                        {
                            string paths, error;
                            bool ok = CompanionInstaller.Install(out paths, out error);
                            compErr = error;
                            return ok;
                        });
                    }
                    catch (Exception ex)
                    {
                        compErr = ex.Message;
                    }
                    if (IsDisposed) return;
                    if (!compOk && !string.IsNullOrEmpty(compErr))
                        Log.Write("wizard.companion: " + compErr);
                }

                _cfg.Save();
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Log.Write("wizard.finish", ex);
                if (!IsDisposed)
                {
                    _btnNext.Enabled = true;
                    _btnBack.Enabled = true;
                    _btnSkip.Enabled = true;
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
