using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PainelKings.Core;

namespace PainelKings
{
    public sealed class MainForm : Form
    {
        private static readonly CultureInfo PtBr = new CultureInfo("pt-BR");
        private const long MoneyCap = 999999999999L;

        private readonly Label _lblSavePath;
        private readonly Label _lblMoney;
        private readonly Label _lblXp;
        private readonly Label _lblGarages;
        private readonly TextBox _log;
        private readonly Button _btnAdd100k;
        private readonly Button _btnAdd1M;
        private readonly Button _btnSetMoney;
        private readonly Button _btnMaxXp;
        private readonly Button _btnGarages;
        private readonly Button _btnUnlockMap;
        private readonly Button _btnDrivers;
        private readonly Button _btnDealers;
        private readonly Button _btnRestore;

        private SiiSaveFile _save;
        private SiiDocument _doc;

        public MainForm()
        {
            Text = "Painel Kings — ETS2 v1.2";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 652);
            MinimumSize = new Size(576, 691);
            Font = new Font("Segoe UI", 10f);
            BackColor = Color.FromArgb(23, 24, 28);
            ForeColor = Color.White;

            var title = new Label
            {
                Text = "👑 Painel Kings — ETS2 v1.2",
                Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                ForeColor = Color.FromArgb(242, 194, 48),
                AutoSize = true,
                Location = new Point(16, 12)
            };
            Controls.Add(title);

            _lblSavePath = new Label
            {
                Text = "Save: (procurando…)",
                AutoSize = false,
                Location = new Point(16, 52),
                Size = new Size(420, 36),
                ForeColor = Color.FromArgb(160, 160, 170)
            };
            Controls.Add(_lblSavePath);

            var btnBrowse = new Button
            {
                Text = "Procurar…",
                Location = new Point(448, 52),
                Size = new Size(96, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(38, 38, 44),
                ForeColor = Color.White
            };
            btnBrowse.FlatAppearance.BorderColor = Color.FromArgb(120, 100, 30);
            btnBrowse.Click += BtnBrowse_Click;
            Controls.Add(btnBrowse);

            var infoBox = new GroupBox
            {
                Text = "Situação atual",
                ForeColor = Color.FromArgb(242, 194, 48),
                Location = new Point(16, 96),
                Size = new Size(528, 92)
            };
            _lblMoney = new Label { Text = "Dinheiro: —", Location = new Point(12, 24), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            _lblXp = new Label { Text = "XP: —", Location = new Point(12, 50), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            _lblGarages = new Label { Text = "Garagens: —", Location = new Point(280, 24), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            infoBox.Controls.Add(_lblMoney);
            infoBox.Controls.Add(_lblXp);
            infoBox.Controls.Add(_lblGarages);
            Controls.Add(infoBox);

            var actionsBox = new GroupBox
            {
                Text = "Ações (1 clique)",
                ForeColor = Color.FromArgb(242, 194, 48),
                Location = new Point(16, 196),
                Size = new Size(528, 260)
            };
            _btnAdd100k = MakeButton("+100 mil", 12, 26, BtnAdd100k_Click);
            _btnAdd1M = MakeButton("+1 milhão", 184, 26, BtnAdd1M_Click);
            _btnSetMoney = MakeButton("Definir dinheiro…", 356, 26, BtnSetMoney_Click);
            _btnMaxXp = MakeButton("XP e habilidades no máximo", 12, 70, BtnMaxXp_Click, 250);
            _btnGarages = MakeButton("Comprar todas as garagens", 280, 70, BtnGarages_Click, 236);
            _btnUnlockMap = MakeButton("Desbloquear mapa (100%)", 12, 114, BtnUnlockMap_Click, 504);
            _btnDrivers = MakeButton("Upar motoristas (contratados e agência)", 12, 158, BtnDrivers_Click, 504);
            _btnDealers = MakeButton("Desbloquear concessionárias e agências", 12, 202, BtnDealers_Click, 504);
            _btnAdd1M.BackColor = Color.FromArgb(242, 194, 48);
            _btnAdd1M.ForeColor = Color.Black;
            _btnAdd1M.FlatAppearance.BorderColor = Color.FromArgb(242, 194, 48);
            actionsBox.Controls.Add(_btnAdd100k);
            actionsBox.Controls.Add(_btnAdd1M);
            actionsBox.Controls.Add(_btnSetMoney);
            actionsBox.Controls.Add(_btnMaxXp);
            actionsBox.Controls.Add(_btnGarages);
            actionsBox.Controls.Add(_btnUnlockMap);
            actionsBox.Controls.Add(_btnDrivers);
            actionsBox.Controls.Add(_btnDealers);
            Controls.Add(actionsBox);

            _btnRestore = new Button
            {
                Text = "Restaurar backup",
                Location = new Point(16, 464),
                Size = new Size(180, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(38, 38, 44),
                ForeColor = Color.White
            };
            _btnRestore.FlatAppearance.BorderColor = Color.FromArgb(120, 100, 30);
            _btnRestore.Click += BtnRestore_Click;
            Controls.Add(_btnRestore);

            _log = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(16, 502),
                Size = new Size(528, 104),
                Font = new Font("Consolas", 9f),
                BackColor = Color.FromArgb(13, 13, 16),
                ForeColor = Color.FromArgb(216, 216, 216)
            };
            Controls.Add(_log);

            var footer = new Label
            {
                Text = "Feito por Leandro Kings",
                AutoSize = true,
                Location = new Point(16, 616),
                ForeColor = Color.FromArgb(160, 160, 170)
            };
            Controls.Add(footer);

            var btnInsta = new Button
            {
                Text = "Instagram",
                Location = new Point(306, 612),
                Size = new Size(118, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(166, 38, 164),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnInsta.FlatAppearance.BorderColor = Color.FromArgb(166, 38, 164);
            btnInsta.Click += (snd, ev) => OpenLink("https://www.instagram.com/kings_leandro");
            Controls.Add(btnInsta);

            var btnDonate = new Button
            {
                Text = "❤ Donate",
                Location = new Point(432, 612),
                Size = new Size(112, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(242, 194, 48),
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDonate.FlatAppearance.BorderColor = Color.FromArgb(242, 194, 48);
            btnDonate.Click += (snd, ev) => OpenLink("https://livepix.gg/leandrokings");
            Controls.Add(btnDonate);

            Load += OnLoad;
        }

        private static void OpenLink(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* navegador padrao indisponivel */ }
        }

        private Button MakeButton(string text, int x, int y, EventHandler onClick, int width = 160)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(38, 38, 44),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(120, 100, 30);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(52, 48, 32);
            b.Click += onClick;
            return b;
        }

        private void Log(string msg)
        {
            _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
        }

        private void OnLoad(object sender, EventArgs e)
        {
            var candidates = SiiSaveFile.FindSaveCandidates();
            if (candidates.Count > 0)
            {
                TryLoad(candidates[0]);
            }
            else
            {
                _lblSavePath.Text = "Save: nenhum game.sii encontrado automaticamente.";
                Log("Nenhum save encontrado. Use o botão Procurar… para escolher o game.sii.");
                SetActionsEnabled(false);
            }
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Escolha o arquivo game.sii do save";
                dlg.Filter = "Save do ETS2 (game.sii)|game.sii|Arquivos SII (*.sii)|*.sii|Todos os arquivos (*.*)|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    TryLoad(dlg.FileName);
            }
        }

        private void TryLoad(string path)
        {
            try
            {
                _save = SiiSaveFile.Load(path);
                _doc = SiiDocument.Parse(_save.Text);
                _lblSavePath.Text = "Save: " + path;
                Log($"Save carregado: {path}" + (_save.WasEncrypted ? " (ScsC descriptografado)" : " (texto puro)"));
                RefreshInfo();
                SetActionsEnabled(true);
            }
            catch (Exception ex)
            {
                _save = null;
                _doc = null;
                SetActionsEnabled(false);
                Log("Erro ao carregar o save: " + ex.Message);
                MessageBox.Show(this, "Não consegui ler esse save:\n" + ex.Message,
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RefreshInfo()
        {
            if (_doc == null) return;
            long money = _doc.GetMoney() ?? 0;
            long xp = _doc.GetExperience() ?? 0;
            int level = SiiDocument.LevelForXp(xp);
            _lblMoney.Text = "Dinheiro: " + money.ToString("N0", PtBr);
            _lblXp.Text = $"XP: {xp.ToString("N0", PtBr)}  (nível {level})";
            _lblGarages.Text = $"Garagens: {_doc.GaragesOwned} de {_doc.GarageCount} compradas";
        }

        private void SetActionsEnabled(bool enabled)
        {
            _btnAdd100k.Enabled = enabled;
            _btnAdd1M.Enabled = enabled;
            _btnSetMoney.Enabled = enabled;
            _btnMaxXp.Enabled = enabled;
            _btnGarages.Enabled = enabled;
            _btnUnlockMap.Enabled = enabled;
            _btnDrivers.Enabled = enabled;
            _btnDealers.Enabled = enabled;
            _btnRestore.Enabled = enabled;
        }

        /// <summary>Common guarded write flow: confirm → game closed? → backup → edit → write → verify.</summary>
        private void ApplyEdit(string confirmText, Action edit, Func<string> verifyAndDescribe)
        {
            if (_save == null || _doc == null) return;
            if (MessageBox.Show(this, confirmText, "Painel Kings — ETS2",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            if (SiiSaveFile.GameIsRunning())
            {
                MessageBox.Show(this, "O Euro Truck Simulator 2 está aberto.\nFecha o jogo antes de aplicar.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Log("Aplicação bloqueada: o jogo está aberto.");
                return;
            }
            try
            {
                string backup = _save.Backup();
                Log("Backup criado: " + Path.GetFileName(backup));
                edit();
                _save.WriteText(_doc.ToText());
                // verify: re-read from disk and describe the result from the fresh copy
                var fresh = _save.Reload();
                _doc = SiiDocument.Parse(fresh.Text);
                string description = verifyAndDescribe();
                RefreshInfo();
                Log("✔ " + description);
                MessageBox.Show(this, description, "Painel Kings — ETS2",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("Erro ao aplicar: " + ex.Message);
                MessageBox.Show(this, "Erro ao aplicar a alteração:\n" + ex.Message +
                    "\n\nO backup continua na pasta do save, se precisar restaurar.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Error);
                TryLoad(_save.Path);
            }
        }

        private void BtnAdd100k_Click(object sender, EventArgs e)
        {
            long current = _doc.GetMoney() ?? 0;
            long target = Math.Min(current + 100000, MoneyCap);
            ApplyEdit($"Adicionar 100 mil ao dinheiro?\n\nDe {current.ToString("N0", PtBr)} para {target.ToString("N0", PtBr)}.",
                () => _doc.SetMoney(target),
                () => $"Dinheiro agora: {(_doc.GetMoney() ?? 0).ToString("N0", PtBr)}");
        }

        private void BtnAdd1M_Click(object sender, EventArgs e)
        {
            long current = _doc.GetMoney() ?? 0;
            long target = Math.Min(current + 1000000, MoneyCap);
            ApplyEdit($"Adicionar 1 milhão ao dinheiro?\n\nDe {current.ToString("N0", PtBr)} para {target.ToString("N0", PtBr)}.",
                () => _doc.SetMoney(target),
                () => $"Dinheiro agora: {(_doc.GetMoney() ?? 0).ToString("N0", PtBr)}");
        }

        private void BtnSetMoney_Click(object sender, EventArgs e)
        {
            long current = _doc.GetMoney() ?? 0;
            string input = Prompt.Show(this, "Definir dinheiro",
                "Novo valor do dinheiro:", current.ToString(PtBr));
            if (input == null) return;
            string digits = new string(input.Where(c => char.IsDigit(c) || c == '-').ToArray());
            if (!long.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out long target) || target < 0)
            {
                MessageBox.Show(this, "Valor inválido. Digite um número maior ou igual a zero.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (target > MoneyCap) target = MoneyCap;
            ApplyEdit($"Definir o dinheiro para {target.ToString("N0", PtBr)}?",
                () => _doc.SetMoney(target),
                () => $"Dinheiro agora: {(_doc.GetMoney() ?? 0).ToString("N0", PtBr)}");
        }

        private void BtnMaxXp_Click(object sender, EventArgs e)
        {
            SiiDocument.XpSkillsResult res = null;
            ApplyEdit("Colocar o XP no nível máximo (150) e todas as habilidades no nível 6?",
                () => res = _doc.MaxXpAndSkills(),
                () => $"XP agora: {(_doc.GetExperience() ?? 0).ToString("N0", PtBr)} (nível {SiiDocument.LevelForXp(_doc.GetExperience() ?? 0)}), {res?.SkillsMaxed ?? 0} habilidades no máximo.");
        }

        private void BtnGarages_Click(object sender, EventArgs e)
        {
            SiiDocument.GarageResult res = null;
            ApplyEdit("Comprar TODAS as garagens e deixar todas no tamanho Grande (5 vagas)?",
                () => res = _doc.BuyAllGarages(),
                () => $"Garagens: {res?.Changed ?? 0} compradas/ampliadas, {res?.AlreadyLarge ?? 0} já eram grandes, de {res?.Total ?? 0} no total.");
        }

        private void BtnUnlockMap_Click(object sender, EventArgs e)
        {
            SiiDocument.MapUnlockResult res = null;
            ApplyEdit("Desbloquear o mapa inteiro (100% descoberto)?",
                () => res = _doc.UnlockMap(SiiDocument.LoadFullDiscoveredList()),
                () => $"Mapa desbloqueado: {(res?.After ?? 0).ToString("N0", PtBr)} itens descobertos ({(res?.Added ?? 0).ToString("N0", PtBr)} novos adicionados; antes eram {(res?.Before ?? 0).ToString("N0", PtBr)}).");
        }

        private void BtnDrivers_Click(object sender, EventArgs e)
        {
            var targets = _doc.CollectDriverTargets();
            if (targets.Hired.Count == 0 && targets.Agency.Count == 0)
            {
                Log("Nenhum motorista contratado ou em oferta na agência foi encontrado — nada foi alterado.");
                MessageBox.Show(this, "Nenhum motorista contratado ou em oferta na agência foi encontrado — nada foi alterado.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SiiDocument.DriversResult res = null;
            ApplyEdit("Upar os motoristas contratados e os candidatos atuais da agência (habilidades e XP no máximo)?",
                () => res = _doc.MaxDrivers(),
                () => $"Motoristas upados: {res?.Hired ?? 0} contratado(s) e {res?.Agency ?? 0} da agência (habilidades e XP no máximo).");
        }

        private void BtnDealers_Click(object sender, EventArgs e)
        {
            SiiDocument.DealersResult res = null;
            ApplyEdit("Desbloquear todas as concessionárias e agências de recrutamento do mapa?",
                () => res = _doc.UnlockDealersAgencies(SiiDocument.LoadFullDealersList(), SiiDocument.LoadFullAgenciesList()),
                () => $"Concessionárias desbloqueadas: {res?.TotalDealers ?? 0}. Agências desbloqueadas: {res?.TotalAgencies ?? 0}.");
        }

        private void BtnRestore_Click(object sender, EventArgs e)
        {
            if (_save == null) return;
            var backups = SiiSaveFile.ListBackups(_save.Path);
            if (backups.Count == 0)
            {
                MessageBox.Show(this, "Nenhum backup do Painel Kings encontrado nesta pasta.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string newest = backups[0];
            if (MessageBox.Show(this,
                    $"Restaurar o backup mais recente?\n\n{Path.GetFileName(newest)}\n({File.GetLastWriteTime(newest):dd/MM/yyyy HH:mm:ss})\n\nO save atual será substituído (um backup dele também será feito antes).",
                    "Painel Kings — ETS2", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            if (SiiSaveFile.GameIsRunning())
            {
                MessageBox.Show(this, "O Euro Truck Simulator 2 está aberto.\nFecha o jogo antes de restaurar.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string preRestore = _save.Backup();
                Log("Backup do estado atual antes de restaurar: " + Path.GetFileName(preRestore));
                string dir = Path.GetDirectoryName(_save.Path);
                string tmp = Path.Combine(dir, "game.sii.tmp-painel");
                File.Copy(newest, tmp, true);
                File.Replace(tmp, _save.Path, null);
                Log("Backup restaurado: " + Path.GetFileName(newest));
                TryLoad(_save.Path);
                MessageBox.Show(this, "Backup restaurado com sucesso.",
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("Erro ao restaurar: " + ex.Message);
                MessageBox.Show(this, "Erro ao restaurar o backup:\n" + ex.Message,
                    "Painel Kings — ETS2", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static class Prompt
        {
            public static string Show(IWin32Window owner, string title, string label, string initial)
            {
                using (var form = new Form())
                {
                    form.Text = title;
                    form.StartPosition = FormStartPosition.CenterParent;
                    form.ClientSize = new Size(340, 120);
                    form.FormBorderStyle = FormBorderStyle.FixedDialog;
                    form.MaximizeBox = false;
                    form.MinimizeBox = false;
                    var lbl = new Label { Text = label, Location = new Point(12, 12), AutoSize = true };
                    var txt = new TextBox { Text = initial, Location = new Point(12, 38), Size = new Size(316, 24) };
                    var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(172, 76), Size = new Size(75, 28) };
                    var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(253, 76), Size = new Size(75, 28) };
                    form.Controls.Add(lbl);
                    form.Controls.Add(txt);
                    form.Controls.Add(ok);
                    form.Controls.Add(cancel);
                    form.AcceptButton = ok;
                    form.CancelButton = cancel;
                    return form.ShowDialog(owner) == DialogResult.OK ? txt.Text : null;
                }
            }
        }
    }
}
