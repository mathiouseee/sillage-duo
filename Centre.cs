using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using D = System.Collections.Generic.Dictionary<string,object>;
[assembly:AssemblyTitle("Sillage · Duo")]
[assembly:AssemblyProduct("Sillage · Duo")]
[assembly:AssemblyFileVersion("0.2.0.0")]
namespace Duo {
 internal sealed class Centre : Form {
   const string Hote="app.sillage-duo.invalid";
   const string Url="https://"+Hote+"/index.html";
   static readonly string Racine=AppDomain.CurrentDomain.BaseDirectory;
   readonly WebView2 web=new WebView2();
   readonly Timer tempo=new Timer{Interval=1600};
   readonly Systeme machine=new Systeme();
   readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=32000,RecursionLimit=9};
   Canal canal;
   bool ferme,pret;
#if ESSAI
   readonly string role;
   readonly string qa;
   void Journal(string s){File.AppendAllText(qa+".log",s+"\r\n");}
#endif
   Centre(string mode){
     Text="Sillage    /    Duo";BackColor=Color.FromArgb(11,21,29);StartPosition=FormStartPosition.CenterScreen;
     AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
     var ecran=Screen.PrimaryScreen.WorkingArea;
     MinimumSize=new Size(650,520);ClientSize=new Size(Math.Min(1180,ecran.Width-36),Math.Min(816,ecran.Height-72));
     Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
     web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=BackColor;Controls.Add(web);
#if ESSAI
     if(!System.Text.RegularExpressions.Regex.IsMatch(mode,@"\A(serveur|client|reprise|coupure|seul|petit)\z"))throw new ArgumentException("Scénario de test");
     StartPosition=FormStartPosition.Manual;Location=new Point(-16000,-16000);role=mode;qa=Path.Combine(Racine,"essai-"+role);ShowInTaskbar=false;Opacity=.01;
     ClientSize=new Size(mode=="petit"?812:1280,mode=="petit"?648:860);
#endif
     Shown+=async (o,e)=>await Demarrer();
     FormClosing+=delegate{ferme=true;tempo.Stop();if(canal!=null)canal.Dispose();};
     tempo.Tick+=delegate{Mesurer();};
   }
   [STAThread] static void Main(string[] args){
     Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
     Application.Run(new Centre(args.Length>0?args[0]:""));
   }
   async Task Demarrer(){
    try{
     var infos=Task.Run(delegate{
       using(var h=System.Security.Cryptography.SHA256.Create()){
         foreach(var kv in Moteur.Ressources){
           using(var f=File.OpenRead(Path.Combine(Racine,"Interface",kv.Key))){
             var id=BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
             if(id!=kv.Value)throw new InvalidDataException("Les fichiers de Duo ne correspondent pas à cette édition.");
           }
         }
       }
       machine.Detecter();
     });
     var profil=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SillageDuo","Public02");
#if ESSAI
     profil=qa+"-profil";
#endif
     var env=await CoreWebView2Environment.CreateAsync(null,profil,null);
     await web.EnsureCoreWebView2Async(env);
     var navigateur=web.CoreWebView2;
     navigateur.SetVirtualHostNameToFolderMapping(Hote,Path.Combine(Racine,"Interface"),CoreWebView2HostResourceAccessKind.Deny);
     navigateur.Settings.AreDefaultContextMenusEnabled=false;navigateur.Settings.AreDevToolsEnabled=false;
     navigateur.Settings.AreHostObjectsAllowed=false;navigateur.Settings.AreBrowserAcceleratorKeysEnabled=false;
     navigateur.Settings.IsStatusBarEnabled=false;navigateur.Settings.IsZoomControlEnabled=false;
     navigateur.Settings.AreDefaultScriptDialogsEnabled=false;
     navigateur.NavigationStarting+=(o,e)=>{if(e.Uri!=Url)e.Cancel=true;};
     navigateur.NewWindowRequested+=(o,e)=>{e.Handled=true;};
     navigateur.PermissionRequested+=(o,e)=>{e.State=CoreWebView2PermissionState.Deny;};
     navigateur.DownloadStarting+=(o,e)=>{e.Cancel=true;};
     navigateur.WebMessageReceived+=Message;
     await infos;
     navigateur.Navigate(Url);
    }catch(Exception e){
#if ESSAI
     Journal("Erreur "+e);Environment.ExitCode=1;
#else
     MessageBox.Show("Démarrage impossible. Décompresse tout le dossier et vérifie que le composant Microsoft Edge WebView2 est disponible.\n"+e.Message,Text);
#endif
     Close();
    }
   }
   void Dire(string k,object data){
     if(!ferme&&web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(json.Serialize(new {type=k,data=data}));
   }
   void Reception(Canal c,string k,object data){
     if(ferme||IsDisposed)return;
     try{BeginInvoke((Action)delegate{
       if(c!=canal||ferme)return;
       if(k=="fini")canal=null;
       Dire(k,data);
       if(k=="joint")Mesurer();
#if ESSAI
       Journal("Canal "+k+(k=="fini"?" "+data:""));
       if(k=="invitation"&&(role=="serveur"||role=="coupure")){
         var tmp=Path.Combine(Racine,"jumelage.tmp");
         File.WriteAllText(tmp,(string)data.GetType().GetProperty("code").GetValue(data,null));
         File.Move(tmp,Path.Combine(Racine,"jumelage.local"));
       }

#endif
     });}catch(InvalidOperationException){}
   }
   void Mesurer(){
     if(!pret||ferme)return;
     var info=machine.Lecture();
     Dire("local",info);
     if(canal!=null&&canal.Joint)canal.Pulsation(info);
   }
   void Parametres(){
     Dire("initial",new{cartes=Canal.Cartes(),client=!String.IsNullOrEmpty(machine.Moonlight),
       hote=!String.IsNullOrEmpty(machine.Sunshine),moteur=Moteur.Id.Substring(0,8),port=Canal.Port});
     Mesurer();
   }
   void Message(object o,CoreWebView2WebMessageReceivedEventArgs args){
    if(ferme||args.Source!=Url)return;
    try{
     var message=args.WebMessageAsJson;
     if(message.Length>32000||message.Contains("__type"))return;
     var p=json.DeserializeObject(message) as D;
     if(p==null)return;
     string k=(string)p["action"];
     if(k=="pret"){
       if(pret)return;
       pret=true;Parametres();tempo.Start();
#if ESSAI
       LancerControle();
#endif
       return;
     }
     if(!pret)return;
     switch(k){
       case "actualiser":Parametres();break;
       case "attendre":case "joindre":
         if(canal!=null&&!canal.Clos)return;
         bool serveur=k=="attendre";
         canal=new Canal(serveur,(string)p["local"],Reception);
         canal.Demarrer(serveur?"":(string)p["ip"],serveur?"":(string)p["code"]);
         break;
       case "accepter":if(canal!=null)canal.Accepter();break;
       case "quitter":if(canal!=null)canal.Dispose();break;
       case "calcul":if(canal!=null)canal.Calculer();break;
       case "retour":if(canal!=null)canal.Retour((D)p["resultat"]);break;
       case "ouvrir":machine.Ouvrir((string)p["outil"]);break;
#if ESSAI
       case "controle":Journal("JS "+(string)p["info"]);break;
#endif
     }
    }
#if ESSAI
    catch(Exception ex){Journal(ex.ToString());
#else
    catch(Exception){
#endif
       Dire("erreur","Commande indisponible sur ce PC.");
    }
   }
#if ESSAI
   Task<string> Js(string js){return web.CoreWebView2.ExecuteScriptAsync(js);}
   async Task Attendre(string js){
      for(int i=0;i<230;i++){
        if(await Js("!!("+js+")")=="true")return;
        await Task.Delay(130);
      }
      throw new Exception("Délai · "+js);
   }
   async Task CapturerPreuve(string nom){
     await Task.Delay(330);
     var taille=await Js("[innerWidth,innerHeight,document.documentElement.clientWidth,document.documentElement.scrollWidth]");
     Journal(nom+" "+taille);
     if(await Js("document.documentElement.clientWidth<document.documentElement.scrollWidth-1")=="true")throw new Exception("Largeur "+nom);
     if(await Js("!!$('code').value || !!$('cle').textContent || !$('confirmation').hidden && !$('liaison').hidden")=="true")throw new Exception("Invitation encore affichée");
     using(var f=new FileStream(qa+"-"+nom+".png",FileMode.Create))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
   }
   bool controle;
   async void LancerControle(){
     if(controle)return;
     controle=true;
     try{
       web.ZoomFactor=96.0/CreateGraphics().DpiX;
       await Attendre("!premier&&mémoires.local.length>0&&$('interface').value==='127.0.0.1'");
       bool distant=role=="serveur"||role=="coupure";
       bool lie=role=="client"||role=="reprise";
       if(distant){
          await Js("$('inviter').click();$('attendre').click()");
          await Attendre("!$('confirmation').hidden&&$('chiffres').textContent.length===7&&!$('accepter').hidden");
          var verification=Path.Combine(Racine,"verification.local");
          for(int i=0;i<110&&!File.Exists(verification);i++)await Task.Delay(130);
          if(File.ReadAllText(verification)!=await Js("$('chiffres').textContent"))throw new Exception("Confirmation différente");
          if(await Js("mémoires.distant.length===0")!="true")throw new Exception("Mesures avant accord");
          await Js("$('accepter').click()");
          await Attendre("joint&&mémoires.distant.length>0");
          if(role=="coupure"){
            await Attendre("!joint||!!calcul||nombre()>=1");
            await Js("$('quitter').click()");
            await Attendre("!joint");
          }else{
            await Attendre("!calcul&&nombre()===3");
            await Js("afficher('simulation')");
            await CapturerPreuve("retour");
            await Attendre("!joint");
          }
       }else{
          if(lie){
            var depot=Path.Combine(Racine,"jumelage.local");
            for(int i=0;i<110&&!File.Exists(depot);i++)await Task.Delay(135);
            string code=File.ReadAllText(depot);
            if(!System.Text.RegularExpressions.Regex.IsMatch(code,@"\A[0-9A-F]{32}\z"))throw new Exception("Jumelage");
            await Js("$('piloter').click();$('adresse').value='127.0.0.1';$('code').value='"+code+"';saisir();$('joindre').click()");
            await Attendre("!$('confirmation').hidden&&$('chiffres').textContent.length===7&&$('accepter').hidden");
            var verification=Path.Combine(Racine,"verification.local");
            File.WriteAllText(verification+".tmp",await Js("$('chiffres').textContent"));
            File.Move(verification+".tmp",verification);
            await Attendre("joint&&mémoires.distant.length>0&&$('latence').textContent!=='—'");
            if(role=="client")await Attendre("mémoires.local.length>1&&mémoires.distant.length>1");
            await CapturerPreuve("ensemble");
          }else{
            await Attendre("mémoires.local.length>1&&$('localcharge').textContent.includes('%')");
            if(role=="seul")await Attendre("$('moonlight').textContent.includes(informations.client?'Ouvrir':'Télécharger')");
            await Js("$('piloter').click()");
            await CapturerPreuve("postes");
            await Js("nav[1].click()");
            await CapturerPreuve("diffusion");
          }
          await Js("nav[2].click();$('calculer').click()");
          await Attendre("nombre()===6&&calcul===null");
          if(role=="client")await Attendre("contributions===3");
          if(role=="reprise")await Attendre("!joint && $('avance').textContent.includes('reprise')");
          var bilan=await Js("résultats");
          File.WriteAllText(qa+"-resultats.json",bilan);
          Journal("Résultats "+await Js("[nombre(),contributions,$('avance').textContent,$('localgraph').textContent,$('localdediee').textContent]"));
          await CapturerPreuve("mesures");
          await Js("$('mesures').querySelectorAll('button')[1].click()");
          await Attendre("idCourbe===1&&$('conclusion').textContent.includes('308 places')");
          if(role=="client"){
            await Task.Delay(1300);
            await Js("$('quitter').click()");await Attendre("!joint");
          }
       }
       Journal("OK");
     }catch(Exception e){Journal("Echec "+e);Environment.ExitCode=12;}
     Close();
   }
#endif
 }
}
