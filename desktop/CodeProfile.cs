using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Forms;
using NillyShellAI;
using NillyHub;

namespace NillyCodePro
{
    internal sealed partial class MainForm
    {
        private readonly FileStream _lease;
        private readonly string _owner="";
        private bool _unreadable;
        internal bool ReloadProfile { get; private set; }

        private bool Member {
            get {
                if(_owner=="" || _lease==null || !AccountScope.CanPersist || _owner!=AccountScope.Key) return false;
                string current;
                return HubIdentity.Load(out current)!="" && current==_owner;
            }
        }
        private string ThemePath {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NillyHub","profiles",_owner,"suite.theme"); }
        }
        private void ChangeTheme() {
            ChooseTheme(_theme.IsDark?EditorTheme.Light():EditorTheme.Suite());
        }
        private void ChooseTheme(EditorTheme value) {
            ApplyTheme(value);
            if(!Member) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
                WriteAtomic(ThemePath,Encoding.ASCII.GetBytes(_theme.IsDark ? "dark" : "light"));
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        private static void WriteAtomic(string file, byte[] data) {
            string tmp=Path.Combine(Path.GetDirectoryName(file),Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllBytes(tmp,data);
                if(File.Exists(file)) File.Replace(tmp,file,null);
                else File.Move(tmp,file);
            } finally { if(File.Exists(tmp))File.Delete(tmp); }
        }
        private byte[] Entropy(string path) {
            return Encoding.UTF8.GetBytes("NillyCodePro|"+_owner+"|"+Path.GetFileName(path));
        }
        private void WritePrivate(string path,byte[] plain) {
            try {
                if(!Member)throw new UnauthorizedAccessException();
                WriteAtomic(path, ProtectedData.Protect(plain,Entropy(path),DataProtectionScope.CurrentUser));
            } finally { Array.Clear(plain,0,plain.Length); }
        }
        private byte[] ReadPrivate(string path) {
            if(!Member)throw new UnauthorizedAccessException();
            return ProtectedData.Unprotect(File.ReadAllBytes(path),Entropy(path),DataProtectionScope.CurrentUser);
        }
        private string ReadPrivateText(string path) {
            byte[] data=ReadPrivate(path);
            try {return Encoding.UTF8.GetString(data);}finally{Array.Clear(data,0,data.Length);}
        }
        private bool ConfirmUnsaved() {
            for(int i=0;i<_tabs.Count;i++) {
                if(!_tabs[i].IsDirty)continue;
                SwitchToTab(i);
                var result=MessageBox.Show(this,"Θέλεις να αποθηκεύσεις τις αλλαγές στο «"+_tabs[i].Title+"»;","NillyCode Pro",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(result==DialogResult.Cancel || (result==DialogResult.Yes && !SaveActiveTab(false)))return false;
            }
            return true;
        }
        private void ManageAccount() {
            SaveCurrentEditorStateToTab();
            if(!ConfirmUnsaved())return;
            if(Member && !SaveSession()) {
                MessageBox.Show(this,"Οι ρυθμίσεις και η λίστα ανοιχτών αρχείων δεν αποθηκεύτηκαν.","NillyCode Pro");
            }
            if(_lease==null) {
                MessageBox.Show(this,"Ο λογαριασμός δεν είναι διαθέσιμος. Άνοιξε ξανά την εφαρμογή αφού κλείσεις το παράθυρο σύνδεσης της σουίτας.","NillyCode Pro");
                return;
            }
            bool available=false;
            
            try {
                available=AccountScope.Change(_lease,delegate {
                    using(var dialog=new AccountDialog(_theme.IsDark,1f,HubIdentity.Load(),delegate(string value,string scope){
                        if(value=="")HubIdentity.Forget();else HubIdentity.Remember(value,scope);
                    },HubIdentity.Post)) dialog.ShowDialog(this);
                    return true;
                });
            } catch(IOException){} catch(UnauthorizedAccessException){}
            string next;
            HubIdentity.Load(out next);
            if(next!=_owner || (next!="" && !Member) ) {
                ReloadProfile=true;

                Close();
                return;
            }
            
            if(!available) MessageBox.Show(this,"Κλείσε τις άλλες εφαρμογές της σουίτας που χρησιμοποιούν τον λογαριασμό και δοκίμασε ξανά.","NillyCode Pro");
        }
    }
}