using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace MonitorDeck
{
    // Finestra principale: colonna compatta (comandi principali) + pannello espandibile con tutti i controlli.
    class MainForm : Form
    {
        readonly DeckApp app;
        readonly float s;
        public readonly Font fTitle, fName, fSub, fSection, fValue, fButton, fRow, fStatus, fIcon, fIconBig;
        readonly PaintedPanel left, right, details;
        readonly ScrollHost scroll;
        readonly ToolTip tips = new ToolTip();
        readonly ContextMenuStrip moreMenu;
        string mainSig, detailsSig;
        int compactH;
        bool syncQueued, updating, positioned, docked;
        public DateTime LastDeactivate = DateTime.MinValue;

        readonly List<PillButton> inputBtns = new List<PillButton>();
        Slider slBright, slContrast, slVol;
        PillButton btnMute, btnTop;
        PowerButton btnPower;
        DropButton btnExpand;
        Banner banner;
        MonitorCard card;
        PaintedPanel.Item statusItem, versionItem;
        readonly Dictionary<byte, Slider> dSliders = new Dictionary<byte, Slider>();
        readonly Dictionary<byte, DropButton> dDrops = new Dictionary<byte, DropButton>();

        public MainForm(DeckApp app)
        {
            this.app = app;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            BackColor = Theme.Border;   // il bordo da 1 px e' lo spazio lasciato libero dai pannelli
            ForeColor = Theme.Text;
            KeyPreview = true;
            Text = AppInfo.Name;
            DoubleBuffered = true;
            TopMost = app.Cfg.TopMost;
            try { Icon = app.WindowIcon; } catch { }

            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;

            fTitle = new Font("Segoe UI Semibold", 12.5f);
            fName = new Font("Segoe UI Semibold", 10.5f);
            fSub = new Font("Segoe UI", 8.5f);
            fSection = new Font("Segoe UI Semibold", 7.75f);
            fValue = new Font("Segoe UI Semibold", 9f);
            fButton = new Font("Segoe UI Semibold", 9.5f);
            fRow = new Font("Segoe UI", 9.5f);
            fStatus = new Font("Segoe UI", 8f);
            fIcon = new Font(Theme.IconFontName, 10f);
            fIconBig = new Font(Theme.IconFontName, 12f);

            left = new PaintedPanel();
            right = new PaintedPanel();
            details = new PaintedPanel();
            scroll = new ScrollHost(details, S(10));
            right.Controls.Add(scroll);
            Controls.Add(left);
            Controls.Add(right);
            left.MouseDown += HeaderMouseDown;
            right.MouseDown += HeaderMouseDown;

            moreMenu = app.BuildMenu(false);
            BuildRightHeader();
            Sync();
        }

        public int S(float v) { return (int)Math.Round(v * s); }
        int CompactW { get { return S(340); } }
        int DetailsW { get { return S(372); } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;          // CS_DROPSHADOW
                cp.Style |= 0x00020000 | 0x00080000;  // WS_MINIMIZEBOX | WS_SYSMENU: riduci a icona dalla barra delle applicazioni
                // ancorata al bordo: niente pulsante sulla barra delle applicazioni ne' voce in Alt+Tab
                if (docked) cp.ExStyle = (cp.ExStyle & ~0x00040000) | 0x00000080; // - APPWINDOW + TOOLWINDOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < S(52) && !app.Docked) Native.DragWindow(Handle);
        }

        // ------------------------------------------------------------ aggiornamento dell'interfaccia

        // Le modifiche arrivano da eventi e thread diversi: si raggruppano in un solo aggiornamento.
        public void RequestSync()
        {
            if (syncQueued || !IsHandleCreated || IsDisposed) return;
            syncQueued = true;
            BeginInvoke((Action)delegate { syncQueued = false; Sync(); });
        }

        public void Sync()
        {
            if (IsDisposed) return;
            SuspendLayout();
            string ms = MainSignature();
            if (ms != mainSig) { mainSig = ms; BuildLeft(); }
            if (app.Expanded)
            {
                string ds = DetailsSignature();
                if (ds != detailsSig) { detailsSig = ds; BuildDetails(); }
            }
            UpdateValues();
            ApplySize();
            ResumeLayout();
        }

        string MainSignature()
        {
            StringBuilder sb = new StringBuilder();
            MonitorState st = app.Current;
            sb.Append(app.Monitors.Count).Append('|').Append(app.Expanded).Append('|').Append(app.Update != null);
            if (st != null)
            {
                sb.Append('|').Append(st.Key).Append(st.MainRead).Append(app.PowerIsOff(st) ? st.Cur(Vcp.Power) : 1)
                  .Append(st.Supports(Vcp.Input)).Append(st.Supports(Vcp.Brightness))
                  .Append(st.Supports(Vcp.Volume)).Append(st.Supports(Vcp.Mute)).Append(st.Supports(Vcp.Contrast)).Append(app.HiddenInputCount(st));
                foreach (KeyValuePair<string, uint> kv in app.InputsFor(st)) sb.Append(kv.Key).Append(kv.Value);
            }
            return sb.ToString();
        }

        public void UpdateValues()
        {
            MonitorState st = app.Current;
            updating = true;
            if (st != null)
            {
                int inp = st.Cur(Vcp.Input);
                foreach (PillButton b in inputBtns) b.Selected = inp >= 0 && (uint)b.Tag2 == (uint)inp;
                SyncSlider(slBright, st, Vcp.Brightness);
                SyncSlider(slContrast, st, Vcp.Contrast);
                SyncSlider(slVol, st, Vcp.Volume);
                if (btnMute != null)
                {
                    bool muted = st.Cur(Vcp.Mute) == 1;
                    btnMute.Text = muted ? Glyphs.Mute : Glyphs.Volume;
                    btnMute.TextColor = muted ? Theme.Warn : (Color?)null;
                    tips.SetToolTip(btnMute, muted ? "Riattiva audio" : "Disattiva audio");
                }
                if (btnPower != null)
                {
                    PowerState ps = st.PowerBusy ? PowerState.Busy
                        : app.PowerIsOff(st) ? PowerState.Off
                        : app.PowerKnown(st) ? PowerState.On : PowerState.Unknown;
                    btnPower.State = ps;
                    string tip = ps == PowerState.Off ? "Accendi il monitor"
                        : ps == PowerState.Busy ? "Comando in corso…"
                        : "Spegni: " + DeckApp.PowerModeName(app.PowerMode(st));
                    if (tips.GetToolTip(btnPower) != tip + "\nTasto destro o freccia: tipo di spegnimento")
                        tips.SetToolTip(btnPower, tip + "\nTasto destro o freccia: tipo di spegnimento");
                }
                foreach (KeyValuePair<byte, Slider> kv in dSliders) SyncSlider(kv.Value, st, kv.Key);
                foreach (KeyValuePair<byte, DropButton> kv in dDrops)
                {
                    int v = st.Cur(kv.Key);
                    kv.Value.Text = v >= 0 ? app.ChoiceName(st, kv.Key, (uint)v) : "–";
                }
            }
            if (btnTop != null)
            {
                btnTop.Selected = app.Cfg.TopMost;
                btnTop.Text = app.Cfg.TopMost ? Glyphs.Pin : Glyphs.Unpin;
            }
            if (btnExpand != null) btnExpand.Glyph = app.Expanded ? Glyphs.Prev : Glyphs.Next;
            bool top = app.Cfg.TopMost || app.Docked;
            if (TopMost != top) TopMost = top;
            if (btnTop != null) btnTop.Visible = !app.Docked;
            updating = false;
            left.Invalidate(true);
            if (app.Expanded) details.Invalidate();
        }

        void SyncSlider(Slider sl, MonitorState st, byte code)
        {
            if (sl == null || sl.Dragging || st.Recent(code)) return;
            sl.Maximum = st.Max(code);
            int v = st.Cur(code);
            if (v >= 0) sl.Value = v;
        }

        void ApplySize()
        {
            int h = compactH;
            if (app.Expanded)
            {
                int want = S(56) + details.Height + S(14) + 2;
                int maxH = S(640);
                if (IsHandleCreated) maxH = Math.Min(maxH, Screen.FromHandle(Handle).WorkingArea.Height - S(40));
                h = Math.Max(compactH, Math.Min(want, maxH));
            }
            int w = app.Expanded ? CompactW + DetailsW : CompactW;

            left.Bounds = new Rectangle(1, 1, CompactW - 1, h - 2);
            if (statusItem != null)
            {
                int sy = h - 2 - S(32);
                statusItem.R = new Rectangle(statusItem.R.X, sy, statusItem.R.Width, statusItem.R.Height);
                versionItem.R = new Rectangle(versionItem.R.X, sy, versionItem.R.Width, versionItem.R.Height);
            }
            right.Visible = app.Expanded;
            right.Bounds = new Rectangle(CompactW + 1, 1, DetailsW - 2, h - 2);
            scroll.Bounds = new Rectangle(S(12), S(56), right.Width - S(12) - S(4), right.Height - S(56) - S(10));

            if (ClientSize.Width != w || ClientSize.Height != h)
            {
                ClientSize = new Size(w, h);
                EnsureOnScreen();
            }
        }

        void EnsureOnScreen()
        {
            if (!Visible) return;
            if (app.Dock != null) { app.Dock.PlaceWindow(); return; }
            Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
            int x = Left, y = Top;
            if (x + Width > wa.Right) x = Math.Max(wa.Left, wa.Right - Width);
            if (y + Height > wa.Bottom) y = Math.Max(wa.Top, wa.Bottom - Height);
            if (x != Left || y != Top) Location = new Point(x, y);
        }

        // ------------------------------------------------------------ colonna compatta

        PillButton IconBtn(Control parent, string glyph, string tip, int x, int y)
        {
            PillButton b = new PillButton();
            b.Ghost = true;
            b.Font = fIcon;
            b.Text = glyph;
            b.Bounds = new Rectangle(x, y, S(32), S(32));
            tips.SetToolTip(b, tip);
            parent.Controls.Add(b);
            return b;
        }

        void Section(PaintedPanel p, string text, int x, int y)
        {
            p.AddText(new Rectangle(x, y, S(220), S(16)), text, fSection, Theme.Muted, TextFormatFlags.Left);
        }

        void BuildLeft()
        {
            left.Reset();
            inputBtns.Clear();
            slBright = slContrast = slVol = null;
            btnMute = null;
            btnExpand = null;
            banner = null;

            MonitorState st = app.Current;
            int W = CompactW - 1, pad = S(18), gap = S(8);
            left.Width = W;

            // Intestazione
            left.AddText(new Rectangle(pad - S(1), S(15), S(170), S(26)), AppInfo.Name, fTitle, Theme.Text, TextFormatFlags.Left);
            int bx = W - S(10) - S(32), by = S(11);
            PillButton bClose = IconBtn(left, Glyphs.Close, "Chiudi", bx, by);
            bClose.Click += delegate { app.CloseWindow(); };
            bx -= S(34);
            PillButton bMin = IconBtn(left, Glyphs.Minimize, "Riduci a icona", bx, by);
            bMin.Click += delegate { if (app.Docked) app.HideWindow(); else WindowState = FormWindowState.Minimized; };
            bx -= S(34);
            PillButton bMore = IconBtn(left, Glyphs.More, "Menu", bx, by);
            bMore.Click += delegate { moreMenu.Show(bMore, new Point(0, bMore.Height + S(2))); };
            bx -= S(34);
            btnTop = IconBtn(left, Glyphs.Unpin, "Sempre in primo piano", bx, by);
            btnTop.Click += delegate { app.SetTopMost(!app.Cfg.TopMost); };

            int y = S(56);
            card = new MonitorCard(this, app);
            int cardW = W - 2 * pad;
            btnPower = null;
            if (st != null)
            {
                // pulsante di accensione accanto alla scheda: vale per il monitor selezionato
                cardW -= S(62) + gap;
                btnPower = new PowerButton(this);
                btnPower.Bounds = new Rectangle(pad + cardW + gap, y, S(62), S(62));
                btnPower.Toggle += delegate { app.TogglePower(); };
                btnPower.MenuRequested += delegate { ShowPowerMenu(btnPower); };
                left.Controls.Add(btnPower);
            }
            card.Bounds = new Rectangle(pad, y, cardW, S(62));
            left.Controls.Add(card);
            y += S(62) + S(20);

            if (st == null)
            {
                left.AddText(new Rectangle(pad, y, W - 2 * pad, S(56)),
                    "Nessun monitor compatibile trovato. Controlla che DDC/CI sia attivo nel menu del monitor, poi aggiorna l'elenco.",
                    fRow, Theme.Muted, TextFormatFlags.WordBreak);
                y += S(60);
                PillButton r = new PillButton();
                r.Font = fButton;
                r.Text = "Aggiorna elenco";
                r.Bounds = new Rectangle(pad, y, S(150), S(36));
                r.Click += delegate { app.RefreshMonitors(); };
                left.Controls.Add(r);
                y += S(36) + S(20);
            }
            else if (!st.MainRead)
            {
                left.AddText(new Rectangle(pad, y, W - 2 * pad, S(20)), "Lettura del monitor…", fRow, Theme.Muted, TextFormatFlags.Left);
                y += S(20) + S(20);
            }
            else if (app.PowerIsOff(st))
            {
                // da spento il monitor non risponde ai comandi: al posto dei controlli, come riaccenderlo
                int pv = st.Cur(Vcp.Power);
                string head = pv == 2 ? "Monitor in standby" : pv == 3 ? "Monitor in sospensione" : pv == 4 ? "Monitor spento (risparmio)" : "Monitor spento";
                left.AddText(new Rectangle(pad, y, W - 2 * pad, S(20)), head, fButton, Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                y += S(24);
                left.AddText(new Rectangle(pad, y, W - 2 * pad, S(60)),
                    "Premi il pulsante rosso qui sopra per riaccenderlo. Se non risponde, usa il tasto di accensione del monitor.",
                    fRow, Theme.Muted, TextFormatFlags.WordBreak);
                y += S(60) + S(16);
            }
            else
            {
                bool any = false;
                List<KeyValuePair<string, uint>> inputs = app.InputsFor(st);
                if (st.Supports(Vcp.Input) && inputs.Count > 0)
                {
                    any = true;
                    Section(left, "INGRESSO", pad, y);
                    int hiddenCount = app.HiddenInputCount(st);
                    if (hiddenCount > 0)
                        left.AddText(new Rectangle(W - pad - S(150), y - S(1), S(150), S(16)),
                            hiddenCount == 1 ? "1 nascosto" : hiddenCount + " nascosti", fStatus, Theme.Muted, TextFormatFlags.Right);
                    y += S(22);
                    int n = inputs.Count;
                    int cols = n <= 3 ? n : (n == 4 ? 2 : 3);
                    int bw = (W - 2 * pad - gap * (cols - 1)) / cols;
                    for (int i = 0; i < n; i++)
                    {
                        int r = i / cols, c = i % cols;
                        PillButton b = new PillButton();
                        b.Font = fButton;
                        b.Text = inputs[i].Key;
                        b.Tag2 = inputs[i].Value;
                        b.Bounds = new Rectangle(pad + c * (bw + gap), y + r * (S(38) + gap), bw, S(38));
                        b.Click += delegate(object sender, EventArgs e) { app.SetChoice(Vcp.Input, (uint)((PillButton)sender).Tag2, false); };
                        b.MouseUp += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Right) ShowInputMenu((PillButton)sender); };
                        tips.SetToolTip(b, "Tasto destro per rinominare o nascondere l'ingresso");
                        left.Controls.Add(b);
                        inputBtns.Add(b);
                    }
                    int rows = (n + cols - 1) / cols;
                    y += rows * S(38) + (rows - 1) * gap + S(20);
                }
                if (st.Supports(Vcp.Brightness))
                {
                    any = true;
                    y = SliderRow("LUMINOSITÀ", Glyphs.Brightness, Vcp.Brightness, y, false, out slBright);
                }
                if (st.Supports(Vcp.Contrast))
                {
                    any = true;
                    y = SliderRow("CONTRASTO", null, Vcp.Contrast, y, false, out slContrast);
                }
                if (st.Supports(Vcp.Volume))
                {
                    any = true;
                    y = SliderRow("VOLUME", Glyphs.Volume, Vcp.Volume, y, st.Supports(Vcp.Mute), out slVol);
                }
                if (!any)
                {
                    left.AddText(new Rectangle(pad, y, W - 2 * pad, S(40)),
                        "Il monitor non risponde ai comandi principali. Prova \"Tutti i controlli\".",
                        fRow, Theme.Muted, TextFormatFlags.WordBreak);
                    y += S(40) + S(16);
                }
            }

            if (st != null)
            {
                btnExpand = new DropButton();
                btnExpand.Font = fButton;
                btnExpand.GlyphFont = fIcon;
                btnExpand.Text = "Tutti i controlli";
                btnExpand.Bounds = new Rectangle(pad, y, W - 2 * pad, S(38));
                btnExpand.Click += delegate { app.SetExpanded(!app.Expanded); };
                left.Controls.Add(btnExpand);
                y += S(38) + S(14);
            }

            if (app.Update != null)
            {
                banner = new Banner(this, app);
                banner.Bounds = new Rectangle(pad, y, W - 2 * pad, S(44));
                left.Controls.Add(banner);
                y += S(44) + S(12);
            }

            statusItem = left.AddText(new Rectangle(pad, y, W - 2 * pad - S(50), S(18)),
                delegate { return app.Status; }, fStatus,
                delegate { return app.StatusIsError ? Theme.Warn : Theme.Muted; },
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            versionItem = left.AddText(new Rectangle(W - pad - S(50), y, S(50), S(18)), "v" + AppInfo.Version, fStatus,
                Color.FromArgb(100, 100, 110), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            y += S(18) + S(14);
            compactH = y + 2;
        }

        int SliderRow(string label, string glyph, byte code, int y, bool muteButton, out Slider result)
        {
            int W = CompactW - 1, pad = S(18);
            Slider sl = new Slider();
            Section(left, label, pad, y);
            left.AddText(new Rectangle(W - pad - S(60), y - S(2), S(60), S(18)),
                delegate { return app.Current != null && app.Current.Cur(code) >= 0 ? sl.Value.ToString() : "–"; },
                fValue, delegate { return Theme.Text; }, TextFormatFlags.Right);
            y += S(20);
            if (muteButton)
            {
                btnMute = IconBtn(left, glyph, "Disattiva audio", pad - S(8), y - S(1));
                btnMute.Font = fIconBig;
                btnMute.Click += delegate { app.ToggleMute(); };
            }
            else if (glyph != null)
            {
                left.AddText(new Rectangle(pad - S(8), y, S(32), S(30)), glyph, fIconBig, Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else
            {
                // icona del contrasto: cerchio con meta' piena
                left.AddDraw(new Rectangle(pad - S(8), y, S(32), S(30)), delegate(Graphics g, Rectangle r)
                {
                    float d = S(15), cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
                    RectangleF c = new RectangleF(cx - d / 2, cy - d / 2, d, d);
                    using (Pen pen = new Pen(Theme.Muted, Math.Max(1f, s * 1.2f))) g.DrawEllipse(pen, c);
                    using (SolidBrush b = new SolidBrush(Theme.Muted)) g.FillPie(b, c.X, c.Y, c.Width, c.Height, 90, 180);
                });
            }
            sl.Bounds = new Rectangle(pad + S(26), y, W - 2 * pad - S(26) + S(6), S(30));
            sl.ValueChanged += delegate
            {
                if (updating) return;
                app.SetContinuous(code, sl.Value, false);
                left.Invalidate();
            };
            left.Controls.Add(sl);
            result = sl;
            return y + S(30) + S(16);
        }

        // ------------------------------------------------------------ pannello "Tutti i controlli"

        void BuildRightHeader()
        {
            int W = DetailsW - 2;
            right.AddText(new Rectangle(S(18), S(15), S(220), S(26)), "Tutti i controlli", fName, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            PillButton bClose = IconBtn(right, Glyphs.Prev, "Riduci", W - S(10) - S(32), S(11));
            bClose.Click += delegate { app.SetExpanded(false); };
            PillButton bRefresh = IconBtn(right, Glyphs.Refresh, "Rileggi i valori dal monitor", W - S(10) - S(32) - S(34), S(11));
            bRefresh.Click += delegate { app.ReloadCurrent(); };
        }

        List<KeyValuePair<string, List<VcpDef>>> PlanDetails(MonitorState st)
        {
            List<KeyValuePair<string, List<VcpDef>>> plan = new List<KeyValuePair<string, List<VcpDef>>>();
            foreach (string group in Vcp.Groups)
            {
                List<VcpDef> rows = new List<VcpDef>();
                foreach (VcpDef d in Vcp.Ordered)
                    if (d.Group == group && !Vcp.IsMain(d.Code) && Show(st, d)) rows.Add(d);
                if (rows.Count > 0) plan.Add(new KeyValuePair<string, List<VcpDef>>(group, rows));
            }
            List<VcpDef> mf = VendorRows(st);
            if (mf.Count > 0 && app.Cfg.VendorCodes) plan.Add(new KeyValuePair<string, List<VcpDef>>("Codici del produttore", mf));
            return plan;
        }

        // Codici E0-FF: ogni produttore li usa a modo suo e non li documenta (Dell lo dichiara apertamente).
        List<VcpDef> VendorRows(MonitorState st)
        {
            List<VcpDef> mf = new List<VcpDef>();
            if (!st.CapsOk) return mf;
            foreach (byte c in st.Codes)
            {
                if (!Vcp.IsManufacturer(c)) continue;
                VcpDef d = new VcpDef();
                d.Code = c;
                d.Name = "Codice " + Vcp.Hex(c);
                d.Kind = st.CapValues.ContainsKey(c) && st.CapValues[c].Count > 0 ? VcpKind.Choice : VcpKind.Continuous;
                if (Show(st, d)) mf.Add(d);
            }
            return mf;
        }

        static bool Show(MonitorState st, VcpDef d)
        {
            switch (d.Kind)
            {
                case VcpKind.Continuous: return st.ReadOk(d.Code) && st.Max(d.Code) > 0 && (!st.CapsOk || st.InCaps(d.Code) || st.ReadOk(d.Code));
                case VcpKind.Choice: return st.InCaps(d.Code) || st.ReadOk(d.Code);
                case VcpKind.Action: return st.InCaps(d.Code);
                case VcpKind.Info: return st.ReadOk(d.Code);
            }
            return false;
        }

        string DetailsSignature()
        {
            MonitorState st = app.Current;
            if (st == null) return "none";
            StringBuilder sb = new StringBuilder();
            sb.Append(st.Key).Append('|').Append(st.DetailsRead).Append('|').Append(app.Cfg.VendorCodes).Append('|');
            if (st.DetailsRead)
            {
                foreach (KeyValuePair<string, List<VcpDef>> g in PlanDetails(st))
                {
                    sb.Append(g.Key).Append(':');
                    foreach (VcpDef d in g.Value) sb.Append(d.Code).Append(d.Kind).Append(st.Max(d.Code)).Append(app.CodeName(st, d.Code)).Append(',');
                }
                sb.Append(VendorRows(st).Count);
            }
            return sb.ToString();
        }

        void BuildDetails()
        {
            details.Reset();
            dSliders.Clear();
            dDrops.Clear();
            int cw = DetailsW - 2 - S(12) - S(4) - S(10);
            details.Width = cw;
            int L = S(6), y = S(2);
            MonitorState st = app.Current;

            if (st == null || !st.DetailsRead)
            {
                details.AddText(new Rectangle(L, y, cw - L, S(40)),
                    st == null ? "Nessun monitor selezionato." : "Lettura dei controlli disponibili…\nCi vuole qualche secondo.",
                    fRow, Theme.Muted, TextFormatFlags.WordBreak);
                details.Height = y + S(44);
                return;
            }

            List<KeyValuePair<string, List<VcpDef>>> plan = PlanDetails(st);
            int vendor = VendorRows(st).Count;
            if (plan.Count == 0)
            {
                details.AddText(new Rectangle(L, y, cw - L, S(40)), "Questo monitor non espone altri controlli standard via DDC/CI.", fRow, Theme.Muted, TextFormatFlags.WordBreak);
                y += S(48);
            }

            foreach (KeyValuePair<string, List<VcpDef>> g in plan)
            {
                string title = g.Key.ToUpperInvariant();
                int tw = TextRenderer.MeasureText(title, fSection, Size.Empty, TextFormatFlags.NoPadding).Width;
                int gy = y;
                details.AddText(new Rectangle(L, gy, cw - L, S(16)), title, fSection, Theme.Muted, TextFormatFlags.Left);
                details.AddDraw(new Rectangle(L + tw + S(10), gy + S(7), cw - L - tw - S(10), 2), delegate(Graphics gr, Rectangle r)
                {
                    using (Pen p = new Pen(Theme.Track)) gr.DrawLine(p, r.Left, r.Top, r.Right, r.Top);
                });
                y += S(26);
                bool isVendor = g.Value.Count > 0 && Vcp.IsManufacturer(g.Value[0].Code);
                if (isVendor)
                {
                    details.AddText(new Rectangle(L, y, cw - L - S(4), S(48)),
                        "Il produttore non ne pubblica il significato: cambiali con cautela (su alcuni monitor spengono lo schermo). Puoi dar loro un nome nella sezione [Nomi] del file .ini.",
                        fStatus, Theme.Muted, TextFormatFlags.WordBreak);
                    y += S(50);
                }
                foreach (VcpDef d in g.Value) y = DetailRow(st, d, y, cw, L);
                if (isVendor)
                {
                    PillButton hide = new PillButton();
                    hide.Font = fRow;
                    hide.Text = "Nascondi codici del produttore";
                    hide.Bounds = new Rectangle(0, y, cw - S(4), S(34));
                    hide.Click += delegate { app.SetVendorCodes(false); };
                    details.Controls.Add(hide);
                    y += S(34) + S(8);
                }
                y += S(12);
            }

            if (vendor > 0 && !app.Cfg.VendorCodes)
            {
                DropButton more = new DropButton();
                more.Font = fRow;
                more.GlyphFont = fIcon;
                more.Glyph = Glyphs.Down;
                more.ForeColor = Theme.Muted;
                more.Text = vendor == 1 ? "Mostra 1 codice del produttore" : "Mostra " + vendor + " codici del produttore";
                more.Bounds = new Rectangle(0, y, cw - S(4), S(34));
                more.Click += delegate { app.SetVendorCodes(true); };
                details.Controls.Add(more);
                y += S(34) + S(12);
            }
            details.Height = y;
        }

        int DetailRow(MonitorState st, VcpDef d, int y, int cw, int L)
        {
            byte code = d.Code;
            switch (d.Kind)
            {
                case VcpKind.Continuous:
                {
                    Slider sl = new Slider();
                    sl.WheelAdjusts = false;
                    details.AddText(new Rectangle(L, y, cw - L - S(60), S(18)), app.CodeName(st, code), fRow, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    details.AddText(new Rectangle(cw - S(60) - S(4), y, S(60), S(18)), delegate { return sl.Value.ToString(); }, fValue,
                        delegate { return Theme.Text; }, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                    y += S(20);
                    sl.Bounds = new Rectangle(0, y, cw, S(28));
                    sl.ValueChanged += delegate
                    {
                        if (updating) return;
                        app.SetContinuous(code, sl.Value, false);
                        details.Invalidate();
                    };
                    details.Controls.Add(sl);
                    dSliders[code] = sl;
                    return y + S(28) + S(10);
                }
                case VcpKind.Choice:
                {
                    details.AddText(new Rectangle(L, y, cw - L - S(180), S(34)), app.CodeName(st, code), fRow, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    DropButton db = new DropButton();
                    db.Font = fRow;
                    db.GlyphFont = fIcon;
                    db.Bounds = new Rectangle(cw - S(176) - S(4), y, S(176), S(34));
                    db.Click += delegate { ShowChoiceMenu(db, code); };
                    details.Controls.Add(db);
                    dDrops[code] = db;
                    return y + S(34) + S(8);
                }
                case VcpKind.Action:
                {
                    details.AddText(new Rectangle(L, y, cw - L - S(140), S(34)), d.Name, fRow, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                    PillButton pb = new PillButton();
                    pb.Font = fButton;
                    pb.Text = d.ActionText;
                    if (d.Danger) pb.TextColor = Theme.Danger;
                    pb.Bounds = new Rectangle(cw - S(124) - S(4), y, S(124), S(34));
                    pb.Click += delegate { app.RunAction(d); };
                    details.Controls.Add(pb);
                    return y + S(34) + S(8);
                }
                case VcpKind.Info:
                {
                    details.AddText(new Rectangle(L, y, cw / 2, S(22)), d.Name, fRow, Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                    details.AddText(new Rectangle(cw / 2, y, cw / 2 - S(4), S(22)),
                        delegate { MonitorState cur = app.Current; return cur != null ? Vcp.FormatInfo(code, cur.Reading(code)) : "–"; },
                        fValue, delegate { return Theme.Text; }, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                    return y + S(24);
                }
            }
            return y;
        }

        void ShowChoiceMenu(DropButton db, byte code)
        {
            MonitorState st = app.Current;
            if (st == null) return;
            ContextMenuStrip m = Theme.NewMenu();
            int cur = st.Cur(code);
            foreach (uint v in st.ChoicesFor(code))
            {
                uint val = v;
                ToolStripMenuItem it = new ToolStripMenuItem(app.ChoiceName(st, code, v));
                it.Checked = cur >= 0 && (uint)cur == v;
                it.Click += delegate { app.SetChoice(code, val, false); };
                m.Items.Add(it);
            }
            if (m.Items.Count == 0) { m.Dispose(); return; }
            m.MinimumSize = new Size(db.Width, 0);
            m.Closed += delegate { BeginInvoke((Action)delegate { m.Dispose(); }); };
            m.Show(db, new Point(0, db.Height + S(2)));
        }

        void ShowInputMenu(PillButton b)
        {
            uint v = (uint)b.Tag2;
            MonitorState st = app.Current;
            if (st == null) return;
            ContextMenuStrip m = Theme.NewMenu();
            m.Items.Add(new ToolStripMenuItem("Rinomina «" + b.Text + "»…", null, delegate { app.RenameInput(v); }));
            if (app.InputRenamed(st, v))
            {
                string original = app.BaseInputName(st, v);
                m.Items.Add(new ToolStripMenuItem("Torna al nome originale («" + original + "»)", null, delegate { app.SetInputName(st, v, null); }));
            }
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem hide = new ToolStripMenuItem("Nascondi «" + b.Text + "»", null, delegate { app.HideInput(v); });
            hide.Enabled = app.InputsFor(st).Count > 1;
            m.Items.Add(hide);
            int hidden = app.HiddenInputCount(st);
            ToolStripMenuItem all = new ToolStripMenuItem(hidden > 0 ? "Mostra tutti gli ingressi (" + hidden + " nascosti)" : "Mostra tutti gli ingressi", null, delegate { app.ShowAllInputs(); });
            all.Enabled = hidden > 0;
            m.Items.Add(all);
            m.Closed += delegate { BeginInvoke((Action)delegate { m.Dispose(); }); };
            m.Show(b, new Point(0, b.Height + S(2)));
        }

        void ShowPowerMenu(Control anchor)
        {
            MonitorState st = app.Current;
            if (st == null) return;
            ContextMenuStrip m = Theme.NewMenu();
            m.ShowItemToolTips = true;
            ToolStripMenuItem title = new ToolStripMenuItem("Tipo di spegnimento");
            title.Enabled = false;
            m.Items.Add(title);
            uint cur = app.PowerMode(st);
            foreach (uint mode in app.PowerModes(st))
            {
                uint val = mode;
                if (mode == 0 && m.Items.Count > 1) m.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem it = new ToolStripMenuItem(DeckApp.PowerModeName(mode));
                it.Checked = mode == cur;
                it.ToolTipText = DeckApp.PowerModeHint(mode);
                it.Click += delegate { app.SetPowerMode(val); };
                m.Items.Add(it);
            }
            m.Items.Add(new ToolStripSeparator());
            bool off = app.PowerIsOff(st);
            ToolStripMenuItem now = new ToolStripMenuItem(off ? "Accendi" : "Spegni adesso", null, delegate { app.TogglePower(); });
            now.Enabled = !st.PowerBusy;
            m.Items.Add(now);
            m.Closed += delegate { BeginInvoke((Action)delegate { m.Dispose(); }); };
            m.Show(anchor, new Point(0, anchor.Height + S(2)));
        }

        public void ShowMonitorMenu(Control anchor)
        {
            ContextMenuStrip m = Theme.NewMenu();
            app.FillMonitorItems(m.Items);
            m.Closed += delegate { BeginInvoke((Action)delegate { m.Dispose(); }); };
            m.Show(anchor, new Point(0, anchor.Height + S(2)));
        }

        // ------------------------------------------------------------ mostra / nascondi

        public void ShowWindow()
        {
            if (!positioned)
            {
                positioned = true;
                Sync();
                Rectangle r = new Rectangle(app.Cfg.X, app.Cfg.Y, Width, Height);
                bool onScreen = false;
                foreach (Screen sc in Screen.AllScreens) if (sc.WorkingArea.IntersectsWith(r)) onScreen = true;
                if (app.Cfg.X == int.MinValue || !onScreen)
                {
                    Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                    r.X = wa.Left + (wa.Width - CompactW) / 2;
                    r.Y = wa.Top + (wa.Height - Height) / 2;
                }
                Location = r.Location;
            }
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Native.SetForegroundWindow(Handle);
            EnsureOnScreen();
        }

        // Ancorata al bordo: la posizione la decide la linguetta, la finestra sta sopra le altre
        public void SetDockedMode(bool on)
        {
            if (docked == on) return;
            docked = on;
            if (IsHandleCreated) UpdateStyles();
            if (!on) positioned = false; // torna dove l'avevi lasciata prima di ancorarla
            UpdateValues();
        }

        // Mostra la finestra dove l'ha messa la linguetta; senza activate non toglie il fuoco alle altre app
        public void ShowDocked(bool activate)
        {
            positioned = true;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            if (!Visible)
            {
                if (activate) Show();
                else
                {
                    Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE);
                    Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                }
            }
            if (activate)
            {
                Activate();
                Native.SetForegroundWindow(Handle);
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            LastDeactivate = DateTime.Now;
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            app.SavePosition();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !app.Exiting)
            {
                e.Cancel = true;
                app.CloseWindow();
            }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F5) app.ReloadCurrent();
            else if (e.KeyCode == Keys.Escape && app.Docked) app.HideWindow();
            else if (e.Control && e.KeyCode == Keys.Tab) app.SelectMonitor(app.CurrentIndex + (e.Shift ? -1 : 1), true);
        }
    }

    // Scheda con il monitor selezionato e le frecce per passare agli altri
    class MonitorCard : Control
    {
        readonly MainForm f;
        readonly DeckApp app;
        readonly PillButton prev, next;
        bool hover;

        public MonitorCard(MainForm f, DeckApp app)
        {
            this.f = f;
            this.app = app;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Cursor = Cursors.Hand;
            prev = Arrow(Glyphs.Prev, "Monitor precedente");
            next = Arrow(Glyphs.Next, "Monitor successivo");
            prev.Click += delegate { app.SelectMonitor(app.CurrentIndex - 1, true); };
            next.Click += delegate { app.SelectMonitor(app.CurrentIndex + 1, true); };
            bool many = app.Monitors.Count > 1;
            prev.Visible = next.Visible = many;
        }

        PillButton Arrow(string glyph, string tip)
        {
            PillButton b = new PillButton();
            b.Ghost = true;
            b.Font = f.fIcon;
            b.Text = glyph;
            new ToolTip().SetToolTip(b, tip);
            Controls.Add(b);
            return b;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int sz = f.S(34);
            prev.Bounds = new Rectangle(f.S(8), (Height - sz) / 2, sz, sz);
            next.Bounds = new Rectangle(Width - f.S(8) - sz, (Height - sz) / 2, sz, sz);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right) f.ShowMonitorMenu(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float rad = f.S(12);
            Theme.FillRound(g, r, rad, Theme.Card);
            if (hover)
                using (GraphicsPath p = Theme.Round(r, rad))
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);

            MonitorState st = app.Current;
            string name, sub;
            if (st == null) { name = "Nessun monitor DDC/CI"; sub = "Clicca per aggiornare l'elenco"; }
            else
            {
                name = app.MonitorName(st);
                sub = st.Entry.Bounds.Width + "×" + st.Entry.Bounds.Height;
                if (st.Entry.Primary) sub += "  ·  principale";
                if (app.Monitors.Count > 1) sub += "  ·  " + (app.CurrentIndex + 1) + " di " + app.Monitors.Count;
            }
            int side = f.S(48);
            // accanto al pulsante di accensione la scheda è più stretta: se non ci sta, si toglie "principale"
            if (st != null && st.Entry.Primary &&
                TextRenderer.MeasureText(sub, f.fSub, Size.Empty, TextFormatFlags.NoPadding).Width > Width - 2 * side)
                sub = sub.Replace("  ·  principale", "");
            TextRenderer.DrawText(g, name, f.fName, new Rectangle(side, f.S(10), Width - 2 * side, f.S(24)), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, sub, f.fSub, new Rectangle(side, f.S(34), Width - 2 * side, f.S(18)), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    // Avviso "nuova versione disponibile"
    class Banner : Control
    {
        readonly MainForm f;
        readonly DeckApp app;
        bool hover;

        public Banner(MainForm f, DeckApp app)
        {
            this.f = f;
            this.app = app;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (e.Button == MouseButtons.Left && !app.UpdateBusy) app.PromptUpdate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), f.S(12), hover ? Theme.BannerHover : Theme.Banner);
            int pad = f.S(14);
            TextRenderer.DrawText(g, Glyphs.Download, f.fIcon, new Rectangle(pad - f.S(2), 0, f.S(20), Height), Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            string text = app.UpdateBusy && app.UpdateText != null ? app.UpdateText
                : (app.Update != null ? "Versione " + app.Update.VersionText + " disponibile" : "");
            TextRenderer.DrawText(g, text, f.fRow, new Rectangle(pad + f.S(26), 0, Width - pad * 2 - f.S(110), Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (!app.UpdateBusy)
                TextRenderer.DrawText(g, "Aggiorna", f.fButton, new Rectangle(Width - pad - f.S(90), 0, f.S(90), Height), Theme.Accent,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    enum PowerState { Unknown, On, Off, Busy }

    // Pulsante di accensione: simbolo rosso su fondo scuro, acceso o spento secondo lo stato del monitor.
    // Clic = accendi/spegni; freccetta in basso a destra o tasto destro = tipo di spegnimento.
    class PowerButton : Control
    {
        static readonly Color RedOn = Color.FromArgb(245, 72, 72);
        static readonly Color RedOff = Color.FromArgb(112, 46, 46);
        static readonly Color RingOn = Color.FromArgb(92, 40, 42);
        static readonly Color FillOff = Color.FromArgb(31, 31, 35);

        readonly MainForm f;
        readonly Timer blink = new Timer();
        readonly Font chevFont;
        PowerState state = PowerState.Unknown;
        bool hover, down, hoverChev, phase;
        MouseButtons pressed;

        public event EventHandler Toggle, MenuRequested;

        public PowerButton(MainForm f)
        {
            this.f = f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Hand;
            chevFont = new Font(Theme.IconFontName, 7f);
            blink.Interval = 380;
            blink.Tick += delegate { phase = !phase; Invalidate(); };
        }

        public PowerState State
        {
            get { return state; }
            set
            {
                if (state == value) return;
                state = value;
                if (state == PowerState.Busy) { phase = false; blink.Start(); } else blink.Stop();
                Invalidate();
            }
        }

        Rectangle ChevRect
        {
            get { int sz = f.S(18); return new Rectangle(Width - sz - f.S(3), Height - sz - f.S(3), sz, sz); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = hoverChev = down = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool c = ChevRect.Contains(e.Location);
            if (c != hoverChev) { hoverChev = c; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressed = e.Button;
            down = e.Button == MouseButtons.Left && !ChevRect.Contains(e.Location);
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            down = false;
            if (!IsDisposed) Invalidate();
            base.OnMouseUp(e);
            if (!ClientRectangle.Contains(e.Location) || e.Button != pressed) return;
            if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && ChevRect.Contains(e.Location)))
            {
                if (MenuRequested != null) MenuRequested(this, EventArgs.Empty);
            }
            else if (e.Button == MouseButtons.Left && state != PowerState.Busy)
            {
                if (Toggle != null) Toggle(this, EventArgs.Empty);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { blink.Dispose(); chevFont.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float rad = f.S(12);

            Color fill = state == PowerState.Off ? FillOff : Theme.Card;
            if (down) fill = Theme.CardDown;
            else if (hover && !hoverChev) fill = Theme.CardHover;
            Theme.FillRound(g, r, rad, fill);
            Color ring = state == PowerState.On ? RingOn : hover ? Theme.Border : Color.Empty;
            if (ring != Color.Empty)
                using (GraphicsPath p = Theme.Round(r, rad))
                using (Pen pen = new Pen(ring)) g.DrawPath(pen, p);

            Color sym;
            switch (state)
            {
                case PowerState.On: sym = RedOn; break;
                case PowerState.Off: sym = hover && !hoverChev ? Color.FromArgb(150, 60, 60) : RedOff; break;
                case PowerState.Busy: sym = phase ? RedOff : RedOn; break;
                default: sym = Color.FromArgb(96, 96, 104); break;
            }

            // simbolo di accensione: cerchio aperto in alto + barretta verticale
            float cx = Width / 2f, cy = Height / 2f + f.S(1), R = Height * 0.21f;
            using (Pen pen = new Pen(sym, Math.Max(2f, f.S(2.6f))))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawArc(pen, cx - R, cy - R, 2 * R, 2 * R, 270 + 38, 360 - 76);
                g.DrawLine(pen, cx, cy - R * 1.28f, cx, cy - R * 0.22f);
            }

            Rectangle cr = ChevRect;
            if (hoverChev) Theme.FillRound(g, cr, f.S(5), Theme.Border);
            TextRenderer.DrawText(g, Glyphs.Down, chevFont, cr, hoverChev ? Theme.Text : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
