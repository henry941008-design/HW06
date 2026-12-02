using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HW06
{
    public partial class Form1 : Form
    {
        static readonly int[][] Wins =
        {
            new[]{0,1,2}, new[]{3,4,5}, new[]{6,7,8},
            new[]{0,3,6}, new[]{1,4,7}, new[]{2,5,8},
            new[]{0,4,8}, new[]{2,4,6}
        };

        readonly Button[] cells = new Button[9];
        readonly char[] board = new char[9];
        readonly Random rng = new Random();
        readonly Dictionary<Button, float> growing = new Dictionary<Button, float>();
        readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer { Interval = 15 };
        readonly System.Windows.Forms.Timer flashTimer = new System.Windows.Forms.Timer { Interval = 250 };
        readonly string statFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HW06_stats.txt");

        Label lblTitle = new Label(), lblStatus = new Label(), lblScore = new Label(),
              lblInfo = new Label(), lblHint = new Label();
        ListBox lstHistory = new ListBox();
        Button btnRestart = new Button(), btnTheme = new Button(), btnSound = new Button();

        bool over, busy, dark, soundOn = true;
        int nodes, wins, draws, losses, moveNo, flashCount, gameId;
        int[] winLine;

        public Form1()
        {
            InitializeComponent();
            BuildUI();
            LoadStats();
            ApplyTheme();
            NewGame();
        }

        // Designer 若有綁定 Load 事件，這個空方法可避免 CS1061 錯誤
        private void Form1_Load(object sender, EventArgs e)
        {
        }

        // ================= 介面（全部用程式碼建立） =================
        private void BuildUI()
        {
            Text = "井字棋 Tic-Tac-Toe｜1142956 HW06";
            ClientSize = new Size(640, 470);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Font = new Font("Microsoft JhengHei UI", 10F);
            KeyDown += OnFormKeyDown;

            lblTitle.Text = "HW06-1142956-徐守正　井字棋（你 X 先手，電腦 O 後手・不敗）";
            lblTitle.Font = new Font("Microsoft JhengHei UI", 12F, FontStyle.Bold);
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(20, 12);
            Controls.Add(lblTitle);

            lblStatus.Font = new Font("Microsoft JhengHei UI", 14F, FontStyle.Bold);
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(20, 45);
            Controls.Add(lblStatus);

            for (int i = 0; i < 9; i++)
            {
                int r = i / 3, c = i % 3;
                var b = new Button
                {
                    Size = new Size(110, 110),
                    Location = new Point(20 + c * 115, 85 + r * 115),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 44F, FontStyle.Bold),
                    Tag = i,
                    TabStop = false,
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderSize = 1;
                b.Click += Cell_Click;
                b.MouseEnter += (s, e) =>
                {
                    int idx = (int)b.Tag;
                    if (!over && !busy && board[idx] == ' ') { b.ForeColor = Color.Gray; b.Text = "X"; }
                };
                b.MouseLeave += (s, e) =>
                {
                    int idx = (int)b.Tag;
                    if (board[idx] == ' ') b.Text = "";
                };
                cells[i] = b;
                Controls.Add(b);
            }

            lblInfo.AutoSize = true;
            lblInfo.Location = new Point(20, 438);
            Controls.Add(lblInfo);

            lblScore.Font = new Font("Microsoft JhengHei UI", 11F, FontStyle.Bold);
            lblScore.AutoSize = true;
            lblScore.Location = new Point(390, 48);
            Controls.Add(lblScore);

            lstHistory.Location = new Point(390, 85);
            lstHistory.Size = new Size(230, 215);
            lstHistory.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(lstHistory);

            SetupButton(btnRestart, "重新開始 (R)", 315, (s, e) => NewGame());
            SetupButton(btnTheme, "切換深色 / 淺色模式", 355, (s, e) => { dark = !dark; ApplyTheme(); });
            SetupButton(btnSound, "音效：開", 395, (s, e) =>
            {
                soundOn = !soundOn;
                btnSound.Text = soundOn ? "音效：開" : "音效：關";
            });

            lblHint.Text = "快捷鍵：1~9 下棋、R 重新開始";
            lblHint.AutoSize = true;
            lblHint.Location = new Point(390, 438);
            Controls.Add(lblHint);

            animTimer.Tick += AnimTick;
            flashTimer.Tick += FlashTick;
        }

        private void SetupButton(Button b, string text, int y, EventHandler click)
        {
            b.Text = text;
            b.Size = new Size(230, 34);
            b.Location = new Point(390, y);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Color.FromArgb(124, 58, 237);
            b.ForeColor = Color.White;
            b.TabStop = false;
            b.Cursor = Cursors.Hand;
            b.Click += click;
            Controls.Add(b);
        }

        // ================= 主題 =================
        private Color CellBack()
        {
            return dark ? Color.FromArgb(51, 65, 85) : Color.White;
        }

        private Color MarkColor(char p)
        {
            if (p == 'X') return dark ? Color.LightSkyBlue : Color.RoyalBlue;
            return dark ? Color.LightCoral : Color.Crimson;
        }

        private void ApplyTheme()
        {
            BackColor = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);
            ForeColor = dark ? Color.WhiteSmoke : Color.Black;
            lstHistory.BackColor = dark ? Color.FromArgb(30, 41, 59) : Color.White;
            lstHistory.ForeColor = ForeColor;
            for (int i = 0; i < 9; i++)
            {
                cells[i].BackColor = CellBack();
                cells[i].FlatAppearance.BorderColor = dark ? Color.SlateGray : Color.LightGray;
                if (board[i] != ' ') cells[i].ForeColor = MarkColor(board[i]);
            }
            if (over && winLine != null)
                foreach (int i in winLine) cells[i].BackColor = Color.Gold;
        }

        // ================= 遊戲流程 =================
        private void NewGame()
        {
            gameId++;
            flashTimer.Stop();
            animTimer.Stop();
            growing.Clear();
            winLine = null;
            over = false;
            busy = false;
            moveNo = 0;
            for (int i = 0; i < 9; i++)
            {
                board[i] = ' ';
                cells[i].Text = "";
                cells[i].BackColor = CellBack();
                cells[i].Font = new Font("Segoe UI", 44F, FontStyle.Bold);
            }
            lstHistory.Items.Clear();
            lblStatus.Text = "輪到你下棋（X）";
            lblInfo.Text = "";
            UpdateScore();
        }

        private async void Cell_Click(object sender, EventArgs e)
        {
            int i = (int)((Button)sender).Tag;
            await PlayerMove(i);
        }

        private async Task PlayerMove(int i)
        {
            if (over || busy || board[i] != ' ') return;
            int myGame = gameId;

            PlaceMark(i, 'X');
            char r = Check(board);
            if (r != ' ') { Finish(r); return; }

            busy = true;
            for (int k = 1; k <= 4; k++)
            {
                lblStatus.Text = "電腦思考中" + new string('.', k % 4);
                await Task.Delay(150);
                if (myGame != gameId) return;   // 思考中按了重新開始
            }

            int m = BestMove();
            PlaceMark(m, 'O');
            lblInfo.Text = "電腦評估了 " + nodes + " 種盤面（Minimax + Alpha-Beta 剪枝）";
            busy = false;

            r = Check(board);
            if (r != ' ') { Finish(r); return; }
            lblStatus.Text = "輪到你下棋（X）";
        }

        private void PlaceMark(int i, char p)
        {
            board[i] = p;
            var b = cells[i];
            b.Text = p.ToString();
            b.ForeColor = MarkColor(p);
            b.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            growing[b] = 12F;
            animTimer.Start();

            moveNo++;
            lstHistory.Items.Add("第 " + moveNo + " 手　" + (p == 'X' ? "玩家" : "電腦") + " " + p + " → " + (i + 1) + " 號格");
            lstHistory.TopIndex = lstHistory.Items.Count - 1;
            Play(p == 'X' ? SystemSounds.Asterisk : SystemSounds.Beep);
        }

        private void Finish(char r)
        {
            over = true;
            busy = false;
            if (r == 'O') { losses++; lblStatus.Text = "電腦獲勝！再挑戰看看吧"; Play(SystemSounds.Hand); }
            else if (r == 'X') { wins++; lblStatus.Text = "你贏了！"; Play(SystemSounds.Exclamation); }
            else { draws++; lblStatus.Text = "平手！你已經做到最好了"; Play(SystemSounds.Question); ShakeForm(); }

            UpdateScore();
            SaveStats();

            winLine = FindLine(board);
            if (winLine != null) { flashCount = 0; flashTimer.Start(); }
        }

        // ================= 動畫 =================
        private void AnimTick(object sender, EventArgs e)
        {
            foreach (var b in growing.Keys.ToList())
            {
                float s = growing[b] + 6F;
                if (s >= 44F) { s = 44F; growing.Remove(b); }
                else growing[b] = s;
                b.Font = new Font("Segoe UI", s, FontStyle.Bold);
            }
            if (growing.Count == 0) animTimer.Stop();
        }

        private void FlashTick(object sender, EventArgs e)
        {
            if (winLine == null) { flashTimer.Stop(); return; }
            flashCount++;
            foreach (int i in winLine)
                cells[i].BackColor = flashCount % 2 == 1 ? Color.Gold : CellBack();
            if (flashCount >= 9) flashTimer.Stop();   // 結束時停在金色
        }

        private async void ShakeForm()
        {
            var p = Location;
            for (int k = 0; k < 6; k++)
            {
                Location = new Point(p.X + (k % 2 == 0 ? 8 : -8), p.Y);
                await Task.Delay(30);
            }
            Location = p;
        }

        // ================= 鍵盤 =================
        private async void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9)
                await PlayerMove(e.KeyCode - Keys.D1);
            else if (e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9)
                await PlayerMove(e.KeyCode - Keys.NumPad1);
            else if (e.KeyCode == Keys.R)
                NewGame();
        }

        // ================= 戰績與音效 =================
        private void UpdateScore()
        {
            lblScore.Text = "戰績　你贏 " + wins + "　平手 " + draws + "　電腦贏 " + losses;
        }

        private void LoadStats()
        {
            try
            {
                if (File.Exists(statFile))
                {
                    var p = File.ReadAllText(statFile).Split(',');
                    wins = int.Parse(p[0]); draws = int.Parse(p[1]); losses = int.Parse(p[2]);
                }
            }
            catch { }
        }

        private void SaveStats()
        {
            try { File.WriteAllText(statFile, wins + "," + draws + "," + losses); }
            catch { }
        }

        private void Play(SystemSound s)
        {
            if (soundOn) s.Play();
        }

        // ================= AI：Minimax + Alpha-Beta（電腦 O 不敗） =================
        private static int[] FindLine(char[] b)
        {
            foreach (var l in Wins)
                if (b[l[0]] != ' ' && b[l[0]] == b[l[1]] && b[l[0]] == b[l[2]]) return l;
            return null;
        }

        // 回傳 'X'、'O'、'D'（平手）或 ' '（尚未結束）
        private static char Check(char[] b)
        {
            var l = FindLine(b);
            if (l != null) return b[l[0]];
            return Array.IndexOf(b, ' ') >= 0 ? ' ' : 'D';
        }

        private int BestMove()
        {
            nodes = 0;
            int best = int.MinValue;
            var moves = new List<int>();
            for (int i = 0; i < 9; i++)
            {
                if (board[i] != ' ') continue;
                board[i] = 'O';
                int score = Minimax(false, 1, int.MinValue, int.MaxValue);
                board[i] = ' ';
                if (score > best) { best = score; moves.Clear(); moves.Add(i); }
                else if (score == best) moves.Add(i);
            }
            return moves[rng.Next(moves.Count)];   // 同分最佳步隨機挑選，仍然不敗
        }

        private int Minimax(bool isO, int depth, int alpha, int beta)
        {
            nodes++;
            char r = Check(board);
            if (r == 'O') return 10 - depth;
            if (r == 'X') return depth - 10;
            if (r == 'D') return 0;

            if (isO)
            {
                int best = int.MinValue;
                for (int i = 0; i < 9; i++)
                {
                    if (board[i] != ' ') continue;
                    board[i] = 'O';
                    best = Math.Max(best, Minimax(false, depth + 1, alpha, beta));
                    board[i] = ' ';
                    alpha = Math.Max(alpha, best);
                    if (beta <= alpha) break;
                }
                return best;
            }
            else
            {
                int best = int.MaxValue;
                for (int i = 0; i < 9; i++)
                {
                    if (board[i] != ' ') continue;
                    board[i] = 'X';
                    best = Math.Min(best, Minimax(true, depth + 1, alpha, beta));
                    board[i] = ' ';
                    beta = Math.Min(beta, best);
                    if (beta <= alpha) break;
                }
                return best;
            }
        }
    }
}