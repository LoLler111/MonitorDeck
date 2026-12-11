using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;

namespace MonitorDeck
{
    enum DockEdge { Left, Top, Right, Bottom }

    // Linguetta semitrasparente su un bordo dello schermo: passandoci sopra col cursore esce la finestra,
    // che rientra quando il cursore se ne va. Si trascina lungo tutta la cornice di qualsiasi monitor.
    class EdgeTab : Form
    {
        const int HoverDelay = 160;     // ms sopra la linguetta prima che esca la finestra
        const int LeaveDelay = 450;     // ms fuori da finestra e linguetta prima che rientri
        const int SlideFrames = 8;

        readonly DeckApp app;
        readonly MainForm win;
        readonly float s;
        readonly Timer hoverTimer = new Timer(), watchTimer = new Timer(), slideTimer = new Timer();
        readonly ContextMenuStrip menu;

        DockEdge edge;
        string screenName;
        Rectangle area;                 // area di lavoro dello schermo della linguetta
        int pos;                        // centro della linguetta lungo il bordo, in pixel dello schermo
        bool hover, pressed, dragging, hiddenForFullscreen;
        Point pressAt;
        bool visited;                   // da quando la finestra e' uscita il cursore ci e' passato sopra
        DateTime outsideSince = DateTime.MaxValue;
        Point slideFrom, slideTo;
        int slideStep, watchTicks;

        public EdgeTab(DeckApp app, MainForm win)
        {
            this.app = app;
            this.win = win;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            Text = AppInfo.Name;
            Cursor = Cursors.Hand;
            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;

            menu = app.BuildMenu(false);

            hoverTimer.Interval = HoverDelay;
            hoverTimer.Tick += delegate
            {
                hoverTimer.Stop();
                if (!pressed && !dragging && !win.Visible && Bounds.Contains(Cursor.Position)) app.PeekWindow();
            };
            watchTimer.Interval = 100;
            watchTimer.Tick += delegate { Watch(); };
            slideTimer.Interval = 15;
            slideTimer.Tick += delegate { SlideStep(); };
            Reload();
        }

        int S(float v) { return (int)Math.Round(v * s); }
        int Thick { get { return S(9); } }
        int Length { get { return S(84); } }
        bool Vertical { get { return edge == DockEdge.Left || edge == DockEdge.Right; } }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // LAYERED | TOOLWINDOW | NOACTIVATE | TOPMOST: trasparente, fuori da barra e Alt+Tab, non ruba il fuoco
                cp.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000 | 0x00000008;
                return cp;
            }
        }

        // ------------------------------------------------------------ posizione

        // Rilegge schermo, lato e posizione dal file .ini (anche dopo un cambio di schermi)
        public void Reload()
        {
            Config c = app.Cfg;
            Screen sc = null;
            foreach (Screen x in Screen.AllScreens)
                if (string.Equals(x.DeviceName, c.DockScreen, StringComparison.OrdinalIgnoreCase)) sc = x;
            if (sc == null) sc = Screen.PrimaryScreen;
            screenName = sc.DeviceName;
            area = sc.WorkingArea;
            edge = c.DockSide;
            int len = Vertical ? area.Height : area.Width;
            int start = Vertical ? area.Top : area.Left;
            pos = start + (c.DockPos < 0 ? 500 : c.DockPos) * len / 1000;
            Render();
            if (win.Visible) PlaceWindow();
        }

        // Prima volta: la linguetta va sul lato (sinistro o destro) piu' vicino alla finestra, alla sua altezza
        public static void InitFrom(Config c, Rectangle near)
        {
            Screen sc = near.Width > 0 ? Screen.FromRectangle(near) : Screen.PrimaryScreen;
            Rectangle wa = sc.WorkingArea;
            Point mid = near.Width > 0 ? new Point(near.Left + near.Width / 2, near.Top + near.Height / 2)
                                       : new Point(wa.Right, wa.Top + wa.Height / 2);
            c.DockScreen = sc.DeviceName;
            c.DockSide = mid.X < wa.Left + wa.Width / 2 ? DockEdge.Left : DockEdge.Right;
            c.DockPos = Math.Max(0, Math.Min(1000, (mid.Y - wa.Top) * 1000 / Math.Max(1, wa.Height)));
        }

        void Save()
        {
            Config c = app.Cfg;
            int len = Vertical ? area.Height : area.Width;
            int start = Vertical ? area.Top : area.Left;
            c.DockScreen = screenName;
            c.DockSide = edge;
            c.DockPos = Math.Max(0, Math.Min(1000, (pos - start) * 1000 / Math.Max(1, len)));
            c.SaveGeneral();
        }

        static int Clamp(int v, int min, int max) { return max < min ? min : Math.Max(min, Math.Min(max, v)); }

        Rectangle TabBounds()
        {
            int t = Thick, l = Length;
            if (Vertical)
            {
                int c = Clamp(pos, area.Top + l / 2, area.Bottom - l / 2);
                int x = edge == DockEdge.Left ? area.Left : area.Right - t;
                return new Rectangle(x, c - l / 2, t, l);
            }
            else
            {
                int c = Clamp(pos, area.Left + l / 2, area.Right - l / 2);
                int y = edge == DockEdge.Top ? area.Top : area.Bottom - t;
                return new Rectangle(c - l / 2, y, l, t);
            }
        }

        // Dove sta la finestra: accanto alla linguetta, centrata su di essa, dentro lo schermo
        Point WindowSpot(Size sz)
        {
            Rectangle t = TabBounds();
            int gap = S(6), x, y;
            switch (edge)
            {
                case DockEdge.Left: x = t.Right + gap; y = t.Top + t.Height / 2 - sz.Height / 2; break;
                case DockEdge.Right: x = t.Left - gap - sz.Width; y = t.Top + t.Height / 2 - sz.Height / 2; break;
                case DockEdge.Top: y = t.Bottom + gap; x = t.Left + t.Width / 2 - sz.Width / 2; break;
                default: y = t.Top - gap - sz.Height; x = t.Left + t.Width / 2 - sz.Width / 2; break;
            }
            return new Point(Clamp(x, area.Left, area.Right - sz.Width), Clamp(y, area.Top, area.Bottom - sz.Height));
        }

        // La finestra ha cambiato dimensione (es. "Tutti i controlli"): resta attaccata alla linguetta
        public void PlaceWindow()
        {
            slideTimer.Stop();
            Point p = WindowSpot(win.Size);
            if (win.Location != p) win.Location = p;
        }

        // Durante il trascinamento la linguetta va sul bordo piu' vicino al cursore, su qualsiasi monitor
        void MoveTo(Point p)
        {
            Screen sc = Screen.FromPoint(p);
            Rectangle wa = sc.WorkingArea;
            int dl = Math.Abs(p.X - wa.Left), dr = Math.Abs(wa.Right - 1 - p.X);
            int dt = Math.Abs(p.Y - wa.Top), db = Math.Abs(wa.Bottom - 1 - p.Y);
            int m = Math.Min(Math.Min(dl, dr), Math.Min(dt, db));
            edge = m == dl ? DockEdge.Left : m == dr ? DockEdge.Right : m == dt ? DockEdge.Top : DockEdge.Bottom;
            screenName = sc.DeviceName;
            area = wa;
            pos = Vertical ? p.Y : p.X;
            Render();
        }

        // ------------------------------------------------------------ disegno (trasparenza per pixel)

        void Render()
        {
            if (IsDisposed) return;
            IntPtr force = Handle;
            Rectangle b = TabBounds();
            if (Bounds != b) Bounds = b;
            bool hot = hover || dragging || win.Visible;

            using (Bitmap bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    float rad = Thick * 0.55f;
                    // il lato attaccato al bordo dello schermo esce dall'immagine: restano arrotondati solo gli angoli interni
                    RectangleF r;
                    switch (edge)
                    {
                        case DockEdge.Left: r = new RectangleF(-rad, 0.5f, b.Width + rad - 0.5f, b.Height - 1f); break;
                        case DockEdge.Right: r = new RectangleF(0.5f, 0.5f, b.Width + rad, b.Height - 1f); break;
                        case DockEdge.Top: r = new RectangleF(0.5f, -rad, b.Width - 1f, b.Height + rad - 0.5f); break;
                        default: r = new RectangleF(0.5f, 0.5f, b.Width - 1f, b.Height + rad); break;
                    }
                    Color fill = hot ? Color.FromArgb(240, Theme.Card) : Color.FromArgb(130, Theme.Card);
                    Color border = hot ? Color.FromArgb(255, Theme.Border) : Color.FromArgb(140, 110, 110, 120);
                    Color grip = hot ? Theme.Accent : Color.FromArgb(170, Theme.Accent);
                    Theme.FillRound(g, r, rad, fill);
                    using (GraphicsPath p = Theme.Round(r, rad))
                    using (Pen pen = new Pen(border)) g.DrawPath(pen, p);

                    using (Pen pen = new Pen(grip, Math.Max(2f, 2.2f * s)))
                    {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        float inset = (Vertical ? b.Height : b.Width) * 0.3f;
                        if (Vertical)
                        {
                            float x = b.Width / 2f;
                            g.DrawLine(pen, x, inset, x, b.Height - inset);
                        }
                        else
                        {
                            float y = b.Height / 2f;
                            g.DrawLine(pen, inset, y, b.Width - inset, y);
                        }
                    }
                }
                Blit(bmp, b.Location);
            }
        }

        void Blit(Bitmap bmp, Point at)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = Native.SelectObject(memDc, hBmp);
                Native.SIZE size = new Native.SIZE();
                size.cx = bmp.Width; size.cy = bmp.Height;
                Native.POINT src = new Native.POINT();
                Native.POINT dst = new Native.POINT();
                dst.X = at.X; dst.Y = at.Y;
                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION();
                blend.BlendOp = 0;               // AC_SRC_OVER
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = 1;           // AC_SRC_ALPHA
                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2); // ULW_ALPHA
            }
            finally
            {
                if (old != IntPtr.Zero) Native.SelectObject(memDc, old);
                if (hBmp != IntPtr.Zero) Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        // ------------------------------------------------------------ mostra / nascondi

        public void ShowTab()
        {
            Render();
            if (!Visible) Show();
            Render();
            watchTimer.Start();
        }

        // Fa uscire la finestra accanto alla linguetta. activate = false quando basta passarci sopra col cursore.
        public void Open(bool activate)
        {
            if (dragging) return;
            visited = Bounds.Contains(Cursor.Position);
            outsideSince = DateTime.MaxValue;
            win.Sync();
            Point to = WindowSpot(win.Size);
            if (!win.Visible || win.WindowState == FormWindowState.Minimized)
            {
                // breve scivolata dal bordo
                Point from = to;
                int d = S(16);
                switch (edge)
                {
                    case DockEdge.Left: from.X -= d; break;
                    case DockEdge.Right: from.X += d; break;
                    case DockEdge.Top: from.Y -= d; break;
                    default: from.Y += d; break;
                }
                win.Location = from;
                win.ShowDocked(activate);
                slideFrom = from;
                slideTo = to;
                slideStep = 0;
                slideTimer.Start();
            }
            else
            {
                PlaceWindow();
                if (activate) win.ShowDocked(true);
            }
            Render();
        }

        public void Retract()
        {
            slideTimer.Stop();
            hoverTimer.Stop();
            if (win.Visible) win.Hide();
            Render();
        }

        void SlideStep()
        {
            slideStep++;
            double t = Math.Min(1.0, (double)slideStep / SlideFrames);
            double e = 1 - Math.Pow(1 - t, 3);
            win.Location = new Point(slideFrom.X + (int)Math.Round((slideTo.X - slideFrom.X) * e),
                                     slideFrom.Y + (int)Math.Round((slideTo.Y - slideFrom.Y) * e));
            if (t >= 1) slideTimer.Stop();
        }

        // La finestra rientra quando il cursore lascia finestra e linguetta, ma non mentre si usa un menu,
        // una finestra di dialogo o si trascina una leva.
        void Watch()
        {
            if (++watchTicks % 5 == 0) CheckScreen();
            if (!win.Visible || dragging || slideTimer.Enabled) return;
            if (win.WindowState == FormWindowState.Minimized) { Retract(); return; }

            Point c = Cursor.Position;
            Rectangle zone = Rectangle.Union(Bounds, win.Bounds);
            zone.Inflate(S(8), S(8));
            if (zone.Contains(c))
            {
                if (win.Bounds.Contains(c) || Bounds.Contains(c)) visited = true;
                outsideSince = DateTime.MaxValue;
                return;
            }
            if (Busy()) { outsideSince = DateTime.MaxValue; return; }
            // aperta dall'icona o da una scorciatoia: resta finche' non la usi o non clicchi altrove
            if (!visited && Native.GetForegroundWindow() == win.Handle) return;
            if (outsideSince == DateTime.MaxValue) outsideSince = DateTime.Now;
            else if ((DateTime.Now - outsideSince).TotalMilliseconds >= LeaveDelay) app.HideWindow();
        }

        static bool Busy()
        {
            if (Control.MouseButtons != MouseButtons.None || Theme.OpenMenus > 0) return true;
            foreach (Form f in Application.OpenForms)
                if (f.Visible && f.Modal) return true;
            return false;
        }

        // Ogni mezzo secondo: schermi o barra delle applicazioni cambiati, app a schermo intero sopra la linguetta
        void CheckScreen()
        {
            if (dragging) return;
            Screen sc = null;
            foreach (Screen x in Screen.AllScreens)
                if (string.Equals(x.DeviceName, screenName, StringComparison.OrdinalIgnoreCase)) sc = x;
            if (sc == null || sc.WorkingArea != area) Reload();

            bool full = FullscreenOn(Screen.FromRectangle(Bounds));
            if (full == hiddenForFullscreen) return;
            hiddenForFullscreen = full;
            if (full) Hide();
            else { Show(); Render(); }
        }

        // Un gioco o un video a schermo intero in primo piano su questo monitor: la linguetta si toglie di mezzo
        bool FullscreenOn(Screen sc)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || fg == win.Handle || Native.IsZoomed(fg)) return false;
            Native.RECT r;
            if (!Native.GetWindowRect(fg, out r)) return false;
            Rectangle b = sc.Bounds;
            if (r.Left > b.Left || r.Top > b.Top || r.Right < b.Right || r.Bottom < b.Bottom) return false;
            StringBuilder cls = new StringBuilder(64);
            Native.GetClassName(fg, cls, cls.Capacity);
            string n = cls.ToString();
            return n != "Progman" && n != "WorkerW" && n != "Shell_TrayWnd";
        }

        // ------------------------------------------------------------ mouse

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Render();
            if (!win.Visible) { hoverTimer.Stop(); hoverTimer.Start(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false;
            hoverTimer.Stop();
            Render();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            pressed = true;
            pressAt = Cursor.Position;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed) return;
            Point p = Cursor.Position;
            if (!dragging && (Math.Abs(p.X - pressAt.X) > S(5) || Math.Abs(p.Y - pressAt.Y) > S(5)))
            {
                dragging = true;
                hoverTimer.Stop();
                Cursor = Cursors.SizeAll;
                if (win.Visible) app.HideWindow();
            }
            if (dragging) MoveTo(p);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                hoverTimer.Stop();
                Native.SetForegroundWindow(Handle); // altrimenti il menu non si chiude cliccando altrove
                menu.Show(Cursor.Position);
                return;
            }
            if (e.Button != MouseButtons.Left || !pressed) return;
            pressed = false;
            if (dragging)
            {
                dragging = false;
                Cursor = Cursors.Hand;
                Save();
                Render();
            }
            else app.ShowWindow();   // clic: apre la finestra e le da' il fuoco
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hoverTimer.Dispose();
                watchTimer.Dispose();
                slideTimer.Dispose();
                menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
