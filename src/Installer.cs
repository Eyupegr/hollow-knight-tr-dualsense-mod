using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbeddedAssembly;

        if (args != null && args.Length == 2)
        {
            if (args[0] == "--install")
            {
                try
                {
                    InstallerCore.Install(args[1], true, true, true, delegate(string m) { Console.WriteLine(m); }, delegate(int p) { });
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("ERROR: " + ex.Message);
                    return 1;
                }
            }
            if (args[0] == "--uninstall")
            {
                try
                {
                    InstallerCore.Uninstall(args[1], delegate(string m) { Console.WriteLine(m); }, delegate(int p) { });
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("ERROR: " + ex.Message);
                    return 1;
                }
            }
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new InstallerForm());
        return 0;
    }

    private static Assembly ResolveEmbeddedAssembly(object sender, ResolveEventArgs args)
    {
        AssemblyName req = new AssemblyName(args.Name);
        if (string.Equals(req.Name, "Mono.Cecil", StringComparison.OrdinalIgnoreCase))
        {
            byte[] data = InstallerCore.ReadResource("Mono.Cecil.dll");
            if (data != null)
            {
                return Assembly.Load(data);
            }
        }
        return null;
    }
}

static class AssemblyPatcher
{
    public static void Patch(string managedDir, Action<string> log)
    {
        string asmPath = Path.Combine(managedDir, "Assembly-CSharp.dll");
        string bakPath = Path.Combine(managedDir, "Assembly-CSharp.dll.bak");
        string patchedPath = Path.Combine(managedDir, "Assembly-CSharp.dll.patched");
        string helperPath = Path.Combine(managedDir, "EyupegrTitle.dll");

        if (!File.Exists(bakPath))
        {
            File.Copy(asmPath, bakPath, false);
            log("  Orijinal Assembly-CSharp.dll yedeklendi (.bak).");
        }
        else
        {
            log("  Mevcut yedekten (Assembly-CSharp.dll.bak) yeniden yaman\u0131yor.");
        }

        DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managedDir);
        ReaderParameters rp = new ReaderParameters();
        rp.AssemblyResolver = resolver;

        AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(bakPath, rp);
        AssemblyDefinition helper = AssemblyDefinition.ReadAssembly(helperPath, rp);
        try
        {
            // Patch 1: SetVersionNumber::Start -> EyupegrBanner::Attach(this.textUi)
            TypeDefinition bannerType = FindType(helper, "EyupegrBanner");
            if (bannerType == null) throw new Exception("EyupegrBanner bulunamad\u0131.");
            MethodDefinition attachMethod = FindMethod(bannerType, "Attach");
            if (attachMethod == null) throw new Exception("EyupegrBanner::Attach bulunamad\u0131.");
            MethodReference attachRef = asm.MainModule.ImportReference(attachMethod);

            TypeDefinition svnType = FindType(asm, "SetVersionNumber");
            if (svnType == null) throw new Exception("SetVersionNumber bulunamad\u0131.");
            FieldDefinition textUiField = FindField(svnType, "textUi");
            if (textUiField == null) throw new Exception("SetVersionNumber::textUi bulunamad\u0131.");
            MethodDefinition startMethod = FindMethod(svnType, "Start");
            if (startMethod == null) throw new Exception("SetVersionNumber::Start bulunamad\u0131.");

            var ins = startMethod.Body.Instructions;
            Instruction ret = ins[ins.Count - 1];
            if (ret.OpCode != OpCodes.Ret) throw new Exception("SetVersionNumber::Start son komut ret de\u011fil.");

            ILProcessor il = startMethod.Body.GetILProcessor();
            il.InsertBefore(ret, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(ret, il.Create(OpCodes.Ldfld, textUiField));
            il.InsertBefore(ret, il.Create(OpCodes.Call, attachRef));
            log("  Yama 1 uyguland\u0131: Mod ba\u015flat\u0131c\u0131 ve versiyon etiketi.");

            // Patch 2: InputHandler::SetActiveGamepadType -> PlayStation5 (7) => GamepadType.PS4 (4)
            TypeDefinition ihType = FindType(asm, "InputHandler");
            if (ihType == null) throw new Exception("InputHandler bulunamad\u0131.");
            MethodDefinition sagtMethod = FindMethod(ihType, "SetActiveGamepadType");
            if (sagtMethod == null) throw new Exception("InputHandler::SetActiveGamepadType bulunamad\u0131.");

            Instruction switchInst = null;
            foreach (Instruction inst in sagtMethod.Body.Instructions)
            {
                if (inst.OpCode == OpCodes.Switch)
                {
                    switchInst = inst;
                    break;
                }
            }
            if (switchInst == null) throw new Exception("SetActiveGamepadType switch bulunamad\u0131.");

            Instruction[] targets = (Instruction[])switchInst.Operand;
            Instruction ps4Target = targets[5];
            if (ps4Target.Next.OpCode != OpCodes.Ldc_I4_4)
            {
                throw new Exception("Beklenmeyen PlayStation switch hedefi.");
            }

            ILProcessor il2 = sagtMethod.Body.GetILProcessor();
            Instruction afterSwitch = switchInst.Next;
            il2.InsertBefore(afterSwitch, il2.Create(OpCodes.Ldloc_0));
            il2.InsertBefore(afterSwitch, il2.Create(OpCodes.Ldc_I4_7));
            il2.InsertBefore(afterSwitch, il2.Create(OpCodes.Beq_S, ps4Target));
            log("  Yama 2 uyguland\u0131: DualSense -> PlayStation tu\u015f simgeleri.");

            asm.Write(patchedPath);
        }
        finally
        {
            helper.Dispose();
            asm.Dispose();
        }

        File.Copy(patchedPath, asmPath, true);
        File.Delete(patchedPath);
    }

    private static TypeDefinition FindType(AssemblyDefinition asm, string name)
    {
        foreach (TypeDefinition t in asm.MainModule.Types)
        {
            if (t.Name == name) return t;
        }
        return null;
    }

    private static MethodDefinition FindMethod(TypeDefinition type, string name)
    {
        foreach (MethodDefinition m in type.Methods)
        {
            if (m.Name == name) return m;
        }
        return null;
    }

    private static FieldDefinition FindField(TypeDefinition type, string name)
    {
        foreach (FieldDefinition f in type.Fields)
        {
            if (f.Name == name) return f;
        }
        return null;
    }
}

static class InstallerCore
{
    public static byte[] ReadResource(string name)
    {
        Assembly self = Assembly.GetExecutingAssembly();
        using (Stream s = self.GetManifestResourceStream(name))
        {
            if (s == null) return null;
            using (MemoryStream ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }
    }

    public static void ExtractResourceToFile(string resourceName, string targetPath)
    {
        Assembly self = Assembly.GetExecutingAssembly();
        using (Stream s = self.GetManifestResourceStream(resourceName))
        {
            if (s == null) throw new Exception("G\u00f6m\u00fcl\u00fc kaynak bulunamad\u0131: " + resourceName);
            using (FileStream fs = File.Create(targetPath))
            {
                s.CopyTo(fs);
            }
        }
    }

    public static void ExtractGZipResourceToFile(string resourceName, string targetPath)
    {
        Assembly self = Assembly.GetExecutingAssembly();
        using (Stream s = self.GetManifestResourceStream(resourceName))
        {
            if (s == null) throw new Exception("G\u00f6m\u00fcl\u00fc kaynak bulunamad\u0131: " + resourceName);
            using (GZipStream gz = new GZipStream(s, CompressionMode.Decompress))
            using (FileStream fs = File.Create(targetPath))
            {
                gz.CopyTo(fs);
            }
        }
    }

    private static void EnsureGameNotRunning()
    {
        if (Process.GetProcessesByName("Hollow Knight").Length > 0 ||
            Process.GetProcessesByName("hollow_knight").Length > 0)
        {
            throw new Exception("Hollow Knight \u015fu an a\u00e7\u0131k! L\u00fctfen \u00f6nce oyunu kapat\u0131p tekrar deneyin.");
        }
    }

    public static string FindDataDir(string inputDir)
    {
        if (string.IsNullOrEmpty(inputDir) || !Directory.Exists(inputDir))
        {
            throw new Exception("Se\u00e7ilen klas\u00f6r bulunamad\u0131.");
        }

        string[] candidates = new string[]
        {
            inputDir,
            Path.Combine(inputDir, "Hollow Knight_Data"),
            Path.Combine(inputDir, "hollow_knight_Data")
        };

        for (int i = 0; i < candidates.Length; i++)
        {
            string c = candidates[i];
            if (File.Exists(Path.Combine(Path.Combine(c, "Managed"), "Assembly-CSharp.dll")))
            {
                return c;
            }
        }

        throw new Exception("Bu klas\u00f6rde Hollow Knight kurulumu bulunamad\u0131 (Managed\\Assembly-CSharp.dll eksik).");
    }

    public static string AutoDetectGameDir()
    {
        List<string> candidates = new List<string>();
        candidates.Add(@"C:\GOG Games\Hollow Knight");
        candidates.Add(@"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight");
        candidates.Add(@"C:\Program Files\Steam\steamapps\common\Hollow Knight");

        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                if (key != null)
                {
                    object sp = key.GetValue("SteamPath");
                    if (sp != null)
                    {
                        string steamPath = sp.ToString().Replace('/', '\\');
                        candidates.Add(Path.Combine(steamPath, @"steamapps\common\Hollow Knight"));

                        string vdfPath = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                        if (File.Exists(vdfPath))
                        {
                            string vdf = File.ReadAllText(vdfPath);
                            MatchCollection matches = Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"");
                            foreach (Match m in matches)
                            {
                                string lib = m.Groups[1].Value.Replace("\\\\", "\\");
                                candidates.Add(Path.Combine(lib, @"steamapps\common\Hollow Knight"));
                            }
                        }
                    }
                }
            }
        }
        catch { }

        candidates.Add(@"D:\Games\Hollow Knight");
        candidates.Add(@"D:\GOG Games\Hollow Knight");
        candidates.Add(@"E:\Games\Hollow Knight");

        for (int i = 0; i < candidates.Count; i++)
        {
            try
            {
                FindDataDir(candidates[i]);
                return candidates[i];
            }
            catch { }
        }
        return "";
    }

    public static void Install(string gameDir, bool installTurkish, bool installDualSense, bool fixDrift, Action<string> log, Action<int> progress)
    {
        EnsureGameNotRunning();
        progress(5);
        string dataDir = FindDataDir(gameDir);
        string managedDir = Path.Combine(dataDir, "Managed");
        log("Oyun klas\u00f6r\u00fc do\u011fruland\u0131: " + dataDir);

        if (installDualSense)
        {
            progress(20);
            log("Native DualSense dosyalar\u0131 kuruluyor...");
            ExtractResourceToFile("EyupegrTitle.dll", Path.Combine(managedDir, "EyupegrTitle.dll"));
            ExtractResourceToFile("DualSenseNative.dll", Path.Combine(managedDir, "DualSenseNative.dll"));
            progress(35);
            AssemblyPatcher.Patch(managedDir, log);
            progress(55);
        }

        if (installTurkish)
        {
            progress(65);
            log("T\u00fcrk\u00e7e Yama (v1.5.78.11833) kuruluyor...");
            string resPath = Path.Combine(dataDir, "resources.assets");
            string resBak = Path.Combine(dataDir, "resources.assets.bak");
            if (File.Exists(resPath) && !File.Exists(resBak))
            {
                File.Copy(resPath, resBak, false);
                log("  Orijinal resources.assets yedeklendi (.bak).");
            }
            ExtractGZipResourceToFile("resources.assets.gz", resPath);
            log("  T\u00fcrk\u00e7e dil dosyas\u0131 yaz\u0131ld\u0131.");
            progress(85);
        }

        if (fixDrift)
        {
            log("Kontrolc\u00fc kayma d\u00fczeltmesi uygulan\u0131yor (NativeInput = 0)...");
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Team Cherry\Hollow Knight"))
            {
                if (key != null)
                {
                    key.SetValue("NativeInput_h1840871570", 0, RegistryValueKind.DWord);
                }
            }
            log("  NativeInput kapat\u0131ld\u0131.");
        }

        progress(100);
        log("Kurulum ba\u015far\u0131yla tamamland\u0131!");
    }

    public static void Uninstall(string gameDir, Action<string> log, Action<int> progress)
    {
        EnsureGameNotRunning();
        progress(10);
        string dataDir = FindDataDir(gameDir);
        string managedDir = Path.Combine(dataDir, "Managed");
        log("Kald\u0131rma i\u015flemi ba\u015flat\u0131ld\u0131: " + dataDir);

        string asmPath = Path.Combine(managedDir, "Assembly-CSharp.dll");
        string bakPath = Path.Combine(managedDir, "Assembly-CSharp.dll.bak");
        if (File.Exists(bakPath))
        {
            File.Copy(bakPath, asmPath, true);
            File.Delete(bakPath);
            log("  Assembly-CSharp.dll orijinal haline d\u00f6nd\u00fcr\u00fcld\u00fc.");
        }
        progress(40);

        string[] modDlls = new string[] { "EyupegrTitle.dll", "DualSenseNative.dll" };
        for (int i = 0; i < modDlls.Length; i++)
        {
            string p = Path.Combine(managedDir, modDlls[i]);
            if (File.Exists(p))
            {
                File.Delete(p);
                log("  Silindi: " + modDlls[i]);
            }
        }
        progress(70);

        string resPath = Path.Combine(dataDir, "resources.assets");
        string resBak = Path.Combine(dataDir, "resources.assets.bak");
        if (File.Exists(resBak))
        {
            File.Copy(resBak, resPath, true);
            File.Delete(resBak);
            log("  resources.assets orijinal haline d\u00f6nd\u00fcr\u00fcld\u00fc.");
        }

        progress(100);
        log("Oyun orijinal haline ba\u015far\u0131yla d\u00f6nd\u00fcr\u00fcld\u00fc.");
    }
}

class InstallerForm : Form
{
    private TextBox txtPath;
    private Button btnBrowse;
    private CheckBox cbTurkish;
    private CheckBox cbDualSense;
    private CheckBox cbFixDrift;
    private ProgressBar progressBar;
    private TextBox txtLog;
    private Button btnInstall;
    private Button btnUninstall;
    private bool busy;

    public InstallerForm()
    {
        Text = "Hollow Knight - T\u00fcrk\u00e7e Yama + Native DualSense Mod";
        Size = new Size(620, 470);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 21, 28);
        ForeColor = Color.FromArgb(234, 239, 247);
        Font = new Font("Segoe UI", 9.5f);

        Label lblTitle = new Label();
        lblTitle.Text = "Hollow Knight \u2014 T\u00fcrk\u00e7e Yama + Native DualSense Mod";
        lblTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Location = new Point(20, 16);
        lblTitle.Size = new Size(565, 28);
        Controls.Add(lblTitle);

        Label lblSub = new Label();
        lblSub.Text = "v1.0  \u2022  Steam & GOG Uyumlu  \u2022  by Ey\u00fcpegr";
        lblSub.ForeColor = Color.FromArgb(148, 163, 184);
        lblSub.Location = new Point(22, 46);
        lblSub.Size = new Size(560, 20);
        Controls.Add(lblSub);

        Label lblDir = new Label();
        lblDir.Text = "Oyun Klas\u00f6r\u00fc:";
        lblDir.Location = new Point(20, 80);
        lblDir.Size = new Size(120, 20);
        Controls.Add(lblDir);

        txtPath = new TextBox();
        txtPath.Location = new Point(20, 102);
        txtPath.Size = new Size(468, 25);
        txtPath.BackColor = Color.FromArgb(30, 35, 46);
        txtPath.ForeColor = Color.White;
        txtPath.BorderStyle = BorderStyle.FixedSingle;
        txtPath.Text = InstallerCore.AutoDetectGameDir();
        Controls.Add(txtPath);

        btnBrowse = new Button();
        btnBrowse.Text = "G\u00f6zat...";
        btnBrowse.Location = new Point(496, 101);
        btnBrowse.Size = new Size(88, 27);
        btnBrowse.BackColor = Color.FromArgb(44, 52, 68);
        btnBrowse.ForeColor = Color.White;
        btnBrowse.FlatStyle = FlatStyle.Flat;
        btnBrowse.FlatAppearance.BorderSize = 0;
        btnBrowse.Click += OnBrowse;
        Controls.Add(btnBrowse);

        cbTurkish = new CheckBox();
        cbTurkish.Text = "T\u00fcrk\u00e7e Yama (v1.5.78.11833 \u2014 otomatik yedek al\u0131r)";
        cbTurkish.Location = new Point(20, 140);
        cbTurkish.Size = new Size(560, 24);
        cbTurkish.Checked = true;
        Controls.Add(cbTurkish);

        cbDualSense = new CheckBox();
        cbDualSense.Text = "Native DualSense Deste\u011fi (USB + BT, Titre\u015fim, Adaptive Triggers, PS Tu\u015f Simgeleri)";
        cbDualSense.Location = new Point(20, 166);
        cbDualSense.Size = new Size(560, 24);
        cbDualSense.Checked = true;
        Controls.Add(cbDualSense);

        cbFixDrift = new CheckBox();
        cbFixDrift.Text = "Kontrolc\u00fc Yukar\u0131-Sola Kayma D\u00fczeltmesi (NativeInput = 0)";
        cbFixDrift.Location = new Point(20, 192);
        cbFixDrift.Size = new Size(560, 24);
        cbFixDrift.Checked = true;
        Controls.Add(cbFixDrift);

        progressBar = new ProgressBar();
        progressBar.Location = new Point(20, 226);
        progressBar.Size = new Size(564, 14);
        progressBar.Minimum = 0;
        progressBar.Maximum = 100;
        Controls.Add(progressBar);

        txtLog = new TextBox();
        txtLog.Location = new Point(20, 250);
        txtLog.Size = new Size(564, 122);
        txtLog.Multiline = true;
        txtLog.ReadOnly = true;
        txtLog.ScrollBars = ScrollBars.Vertical;
        txtLog.BackColor = Color.FromArgb(12, 14, 19);
        txtLog.ForeColor = Color.FromArgb(203, 213, 225);
        txtLog.BorderStyle = BorderStyle.FixedSingle;
        txtLog.Font = new Font("Consolas", 8.5f);
        Controls.Add(txtLog);

        btnInstall = new Button();
        btnInstall.Text = "Kur / G\u00fcncelle";
        btnInstall.Location = new Point(20, 384);
        btnInstall.Size = new Size(274, 36);
        btnInstall.BackColor = Color.FromArgb(74, 124, 255);
        btnInstall.ForeColor = Color.White;
        btnInstall.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        btnInstall.FlatStyle = FlatStyle.Flat;
        btnInstall.FlatAppearance.BorderSize = 0;
        btnInstall.Click += OnInstall;
        Controls.Add(btnInstall);

        btnUninstall = new Button();
        btnUninstall.Text = "Kald\u0131r (Orijinale D\u00f6n)";
        btnUninstall.Location = new Point(310, 384);
        btnUninstall.Size = new Size(274, 36);
        btnUninstall.BackColor = Color.FromArgb(217, 75, 75);
        btnUninstall.ForeColor = Color.White;
        btnUninstall.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        btnUninstall.FlatStyle = FlatStyle.Flat;
        btnUninstall.FlatAppearance.BorderSize = 0;
        btnUninstall.Click += OnUninstall;
        Controls.Add(btnUninstall);

        if (!string.IsNullOrEmpty(txtPath.Text))
        {
            AppendLog("Hollow Knight otomatik alg\u0131land\u0131: " + txtPath.Text);
        }
        else
        {
            AppendLog("L\u00fctfen 'G\u00f6zat...' ile Hollow Knight klas\u00f6r\u00fcn\u00fc se\u00e7in.");
        }
    }

    private void OnBrowse(object sender, EventArgs e)
    {
        using (FolderBrowserDialog fbd = new FolderBrowserDialog())
        {
            fbd.Description = "Hollow Knight oyun klas\u00f6r\u00fcn\u00fc se\u00e7in";
            if (!string.IsNullOrEmpty(txtPath.Text) && Directory.Exists(txtPath.Text))
            {
                fbd.SelectedPath = txtPath.Text;
            }
            if (fbd.ShowDialog() == DialogResult.OK)
            {
                txtPath.Text = fbd.SelectedPath;
            }
        }
    }

    private void SetBusy(bool state)
    {
        busy = state;
        btnInstall.Enabled = !state;
        btnUninstall.Enabled = !state;
        btnBrowse.Enabled = !state;
        txtPath.Enabled = !state;
    }

    private void AppendLog(string msg)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendLog), new object[] { msg });
            return;
        }
        txtLog.AppendText(msg + Environment.NewLine);
    }

    private void SetProgress(int value)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<int>(SetProgress), new object[] { value });
            return;
        }
        progressBar.Value = Math.Max(0, Math.Min(100, value));
    }

    private void OnInstall(object sender, EventArgs e)
    {
        if (busy) return;
        if (!cbTurkish.Checked && !cbDualSense.Checked && !cbFixDrift.Checked)
        {
            MessageBox.Show("L\u00fctfen en az bir se\u00e7enek i\u015faretleyin.", "Uyar\u0131", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string dir = txtPath.Text.Trim();
        bool doTr = cbTurkish.Checked;
        bool doDs = cbDualSense.Checked;
        bool doFix = cbFixDrift.Checked;

        SetBusy(true);
        txtLog.Clear();
        SetProgress(0);

        Thread t = new Thread(delegate()
        {
            try
            {
                InstallerCore.Install(dir, doTr, doDs, doFix, AppendLog, SetProgress);
                BeginInvoke(new Action(delegate()
                {
                    MessageBox.Show("Kurulum tamamland\u0131! Oyunu a\u00e7abilirsiniz.\n\nNot: DualSense i\u00e7in DS4Windows'un kapal\u0131 oldu\u011fundan emin olun.", "Ba\u015far\u0131l\u0131", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    SetBusy(false);
                }));
            }
            catch (Exception ex)
            {
                AppendLog("HATA: " + ex.Message);
                BeginInvoke(new Action(delegate()
                {
                    MessageBox.Show(ex.Message, "Kurulum Hatas\u0131", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SetBusy(false);
                }));
            }
        });
        t.IsBackground = true;
        t.Start();
    }

    private void OnUninstall(object sender, EventArgs e)
    {
        if (busy) return;
        string dir = txtPath.Text.Trim();
        SetBusy(true);
        txtLog.Clear();
        SetProgress(0);

        Thread t = new Thread(delegate()
        {
            try
            {
                InstallerCore.Uninstall(dir, AppendLog, SetProgress);
                BeginInvoke(new Action(delegate()
                {
                    MessageBox.Show("Oyun orijinal haline d\u00f6nd\u00fcr\u00fcld\u00fc.", "Kald\u0131rma Tamamland\u0131", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    SetBusy(false);
                }));
            }
            catch (Exception ex)
            {
                AppendLog("HATA: " + ex.Message);
                BeginInvoke(new Action(delegate()
                {
                    MessageBox.Show(ex.Message, "Kald\u0131rma Hatas\u0131", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SetBusy(false);
                }));
            }
        });
        t.IsBackground = true;
        t.Start();
    }
}
