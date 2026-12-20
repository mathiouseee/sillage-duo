// Une seule liaison locale demandée explicitement. Les deux rôles sont
// asymétriques. Seule la machine invitée ouvre un port sur l'adresse choisie.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Diagnostics;
using D = System.Collections.Generic.Dictionary<string,object>;
namespace Duo {
 internal sealed class Canal : IDisposable {
   internal const int Port=47973;
   internal const int Maximum=16384;
   internal readonly bool Serveur;
   internal volatile bool Joint,Clos;
   internal readonly string Adresse;
   internal string Autre="";
   private TcpListener ecoute;
   private TcpClient tcp;
   private SslStream flux;
   private readonly object ecriture=new object();
   private readonly Action<Canal,string,object> publier;
   private readonly ManualResetEvent accord=new ManualResetEvent(false);
   private System.Threading.Timer delai;
   private X509Certificate2 identite;
   private RSACryptoServiceProvider cle;
   private readonly Stopwatch horloge=Stopwatch.StartNew();
   private long envoi=-1,derniereMesure;
   private int epreuve=-1;
   private long dernierJob=-30000;
   private int deja,confirmationEnCours;
   internal Canal(bool recepteur,string ip,Action<Canal,string,object> action) {
     Serveur=recepteur; Adresse=ip; publier=action;
   }
   internal static bool Locale(string txt){
     IPAddress adr;
     if(!IPAddress.TryParse(txt,out adr)||adr.AddressFamily!=AddressFamily.InterNetwork||adr.ToString()!=txt)return false;
     var b=adr.GetAddressBytes();
#if ESSAI
     if(txt=="127.0.0.1")return true;
#endif
     return (b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==169&&b[1]==254||Tailnet(b))&&b[3]!=255;
   }
   // Plage 100.64.0.0/10 attribuée par Tailscale à chaque appareil du compte.
   static bool Tailnet(byte[] b){return b[0]==100&&(b[1]&0xC0)==64;}
   internal static List<D> Cartes(){
     var r=new List<D>();
#if ESSAI
     r.Add(new D{{"ip","127.0.0.1"},{"type","Essai local"},{"masque","255.0.0.0"},{"debit",0}});
#else
     foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
       var ts=Regex.IsMatch(n.Description+" "+n.Name,"Tailscale",RegexOptions.IgnoreCase);
       if(n.OperationalStatus!=OperationalStatus.Up||!ts&&n.NetworkInterfaceType!=NetworkInterfaceType.Ethernet&&n.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211&&n.NetworkInterfaceType!=NetworkInterfaceType.GigabitEthernet)continue;
       if(!ts&&Regex.IsMatch(n.Description,"VPN|VirtualBox|WireGuard|Hyper-V|VMware|TAP-Windows",RegexOptions.IgnoreCase))continue;
       foreach(var a in n.GetIPProperties().UnicastAddresses){
         var ip=a.Address.ToString();
         if(!Locale(ip)||a.IPv4Mask==null)continue;
         // Une adresse 100.64/10 n'est un réseau de confiance que sur l'adaptateur Tailscale.
         if(ts!=Tailnet(a.Address.GetAddressBytes()))continue;
         var usb=Regex.IsMatch(n.Description,"USB4|Thunderbolt",RegexOptions.IgnoreCase);
         r.Add(new D{{"ip",ip},{"type",ts?"Tailscale":usb?"USB4 / Thunderbolt":n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?"Wi-Fi":"Ethernet"},{"masque",a.IPv4Mask.ToString()},{"debit",ts?0:Math.Max(0,Math.Min(100000,n.Speed/1000000))}});
       }
     }
#endif
     return r;
   }
   internal static bool Voisin(string local,string distant){
     if(!Locale(local)||!Locale(distant))return false;
#if ESSAI
     if(local=="127.0.0.1"&&distant==local)return true;
#endif
     var toutes=Cartes();
     if(toutes.Any(d=>(string)d["ip"]==distant))return false;
     D m=toutes.FirstOrDefault(d=>(string)d["ip"]==local);
     if(m==null)return false;
     var a=IPAddress.Parse(local).GetAddressBytes();var b=IPAddress.Parse(distant).GetAddressBytes();
     // Tailscale publie un masque /32 : tout appareil de la plage est joignable.
     if((string)m["type"]=="Tailscale")return Tailnet(b);
     var z=IPAddress.Parse((string)m["masque"]).GetAddressBytes();
     if(z[0]!=255)return false;
     bool reseau=true,diffusion=true;
     for(int i=0;i<4;i++){
       if((a[i]&z[i])!=(b[i]&z[i]))return false;
       if((b[i]|z[i])!=255)diffusion=false;
       if((b[i]&~z[i])!=0)reseau=false;
     }
     return !reseau&&!diffusion;
   }
   static string Empreinte(X509Certificate c){
     using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(c.GetRawCertData()),0,16).Replace("-","");
   }
   // Le certificat est neuf par session et n'entre jamais dans les magasins
   // de confiance. La clé de jumelage est vérifiée AVANT tout message métier.
   X509Certificate2 Creer(){
     var k=new CspParameters(24);
     k.Flags=CspProviderFlags.CreateEphemeralKey;
     cle=new RSACryptoServiceProvider(2048,k);cle.PersistKeyInCsp=false;
     var req=new CertificateRequest("CN=sillage-duo.invalid",cle,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
     req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
     req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
     var oids=new OidCollection();oids.Add(new Oid("1.3.6.1.5.5.7.3.1"));
     req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(oids,true));
     using(var temporaire=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-4),DateTimeOffset.UtcNow.AddHours(8))){
       string mot=Guid.NewGuid().ToString("N");
       byte[] coffre=temporaire.Export(X509ContentType.Pfx,mot);
       try{return new X509Certificate2(coffre,mot,X509KeyStorageFlags.UserKeySet);}
       finally{Array.Clear(coffre,0,coffre.Length);}
     }
   }
   static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=Maximum,RecursionLimit=6};}
   internal void Accepter(){try{if(Serveur&&!Clos&&Interlocked.CompareExchange(ref confirmationEnCours,0,1)==1)accord.Set();}catch(ObjectDisposedException){}}
   void Etat(string clef,object data){if(!Clos)publier(this,clef,data);}
   internal void Demarrer(string distant,string code){
     Task.Run(()=>Session(distant,code));
   }
   void Session(string distant,string code){
    try{
     if(!Locale(Adresse)||!Cartes().Any(a=>a["ip"].Equals(Adresse)))throw new InvalidOperationException("Choisis une interface réseau active.");
     delai=new System.Threading.Timer(o=>Fin("Invitation expirée. Crée un nouveau code."),null,240000,Timeout.Infinite);
     if(Serveur){
       identite=Creer();
       if(Clos)return;
       ecoute=new TcpListener(IPAddress.Parse(Adresse),Port);ecoute.ExclusiveAddressUse=true;ecoute.Start(1);
       if(Clos)return;
       Etat("invitation",new {ip=Adresse,code=Empreinte(identite)});
       tcp=ecoute.AcceptTcpClient();ecoute.Stop();
       Autre=((IPEndPoint)tcp.Client.RemoteEndPoint).Address.ToString();
       if(!Voisin(Adresse,Autre))throw new IOException();
     }else{
       var pin=Regex.Replace(code.ToUpperInvariant(),@"[\s-]","");
       if(!Voisin(Adresse,distant)||!Regex.IsMatch(pin,@"\A[A-F0-9]{32}\z"))throw new InvalidOperationException("Vérifie le réseau, l’IPv4 et les 32 caractères du code du second PC.");
       Autre=distant;
       tcp=new TcpClient(new IPEndPoint(IPAddress.Parse(Adresse),0));
       var connexion=tcp.ConnectAsync(IPAddress.Parse(distant),Port);
       if(!connexion.Wait(7200))throw new TimeoutException();
       code=pin;
     }
     if(Clos)return;
     tcp.NoDelay=true;tcp.SendTimeout=4300;tcp.ReceiveTimeout=9000;
     if(Serveur){
       flux=new SslStream(tcp.GetStream(),false);
       flux.AuthenticateAsServer(identite,false,SslProtocols.Tls12,false);
     }else{
       flux=new SslStream(tcp.GetStream(),false,delegate(object x,X509Certificate cert,X509Chain chain,SslPolicyErrors errors){
         return cert!=null&&Empreinte(cert)==code;
       });
       flux.AuthenticateAsClient("sillage-duo.invalid",null,SslProtocols.Tls12,false);
     }
     if(!flux.IsEncrypted||!flux.IsSigned)throw new AuthenticationException();
     if(Serveur){
       var d=Lire();
       if(Texte(d,"type")!="demande"||Texte(d,"jeu")!=Moteur.Id)throw new InvalidOperationException("Vérifie que les deux PC utilisent la même édition de Duo.");
       int verification=Entier(d,"confirmation",999999);
       if(verification<100000)throw new IOException();
       Ecrire(new {type="attendre"});
       Interlocked.Exchange(ref confirmationEnCours,1);
       Etat("autoriser",new {ip=Autre,verification=verification});
       if(!accord.WaitOne(90000)||Clos)throw new IOException();
       Ecrire(new {type="bienvenue",jeu=Moteur.Id});
     }else{
       var hasard=new byte[4];
       using(var alea=RandomNumberGenerator.Create())alea.GetBytes(hasard);
       int verification=100000+(int)(BitConverter.ToUInt32(hasard,0)%900000);
       Ecrire(new {type="demande",jeu=Moteur.Id,confirmation=verification});
       if(Texte(Lire(),"type")!="attendre")throw new IOException();
       Etat("attente",new {ip=Autre,verification=verification});tcp.ReceiveTimeout=98000;
       var d=Lire();
       if(Texte(d,"type")!="bienvenue"||Texte(d,"jeu")!=Moteur.Id)throw new IOException();
     }
     if(Clos)return;
     delai.Change(Timeout.Infinite,Timeout.Infinite);tcp.ReceiveTimeout=27000;
     Joint=true;
     Etat("joint",new {ip=Autre,serveur=Serveur});
     int nombre=0;long origine=horloge.ElapsedMilliseconds;
     while(!Clos){
       var d=Lire();
       if(horloge.ElapsedMilliseconds-origine>1000){nombre=0;origine=horloge.ElapsedMilliseconds;}
       if(++nombre>18)throw new IOException();
       Traiter(d);
     }
    }catch(AuthenticationException){Fin("Jumelage refusé. Vérifie le code du second PC et renouvelle l’invitation.");}
     catch(InvalidOperationException ex){Fin(ex.Message);}
#if ESSAI
     catch(Exception ex){
       Fin(ex is EndOfStreamException?"Déconnexion du pair":ex.ToString());
#else
     catch(Exception){
       Fin(Joint?"Liaison terminée. Les calculs locaux restent disponibles.":"Connexion impossible. Vérifie les deux adresses, le réseau privé et l’invitation.");
#endif
     }finally{Fermer();accord.Dispose();}
   }
   D Lire(){
     var lecteur=new BinaryReader(flux,Encoding.UTF8,true);
     int n=lecteur.ReadInt32();
     if(n<2||n>Maximum)throw new IOException();
     byte[] b=lecteur.ReadBytes(n);
     if(b.Length!=n)throw new EndOfStreamException();
     string texte=new UTF8Encoding(false,true).GetString(b);
     if(texte.Contains("__type"))throw new IOException();
     var d=Json().DeserializeObject(texte) as D;
     if(d==null||d.Count>20)throw new IOException();
     return d;
   }
   void Ecrire(object o){
     var b=Encoding.UTF8.GetBytes(Json().Serialize(o));
     if(b.Length>Maximum)throw new IOException();
     lock(ecriture){
       if(Clos)return;
       var sortie=new BinaryWriter(flux,Encoding.UTF8,true);
       sortie.Write(b.Length);sortie.Write(b);sortie.Flush();
     }
   }
   static string Texte(D d,string k){
     object o;
     if(!d.TryGetValue(k,out o)||!(o is string)||((string)o).Length>110)throw new IOException();
     return (string)o;
   }
   static int Entier(D d,string k,int max){
     object o;
     if(!d.TryGetValue(k,out o)||!(o is int)||(int)o<0||(int)o>max)throw new IOException();
     return (int)o;
   }
   internal static D Fiche(D d){
     var o=new D();
     foreach(var k in new[]{"modele","cpu","gpu","systeme","bus","version"})o.Add(k,Texte(d,k));
     foreach(var k in new[]{"memoire","libre","dediee","partagee"})o.Add(k,Entier(d,k,10000000));
     foreach(var k in new[]{"charge","graph","enc","dec","batterie"})o.Add(k,Entier(d,k,101));
     foreach(var k in new[]{"secteur","compteurs"})o.Add(k,Entier(d,k,1));
     o.Add("coeurs",Entier(d,"coeurs",9999));
     if((int)o["libre"]>(int)o["memoire"])throw new IOException();
     return o;
   }
   internal static D Resultat(D d){
     var o=new D();
     o.Add("k",Entier(d,"k",5));
     foreach(var k in new[]{"ms","cadence","vitesse","places","monte","arrive","attente","recette","cout"})o.Add(k,Entier(d,k,8000000));
     object brut;
     if(!d.TryGetValue("serie",out brut)||!(brut is object[])||((object[])brut).Length!=72)throw new IOException();
     var liste=new List<int[]>();
     foreach(object b in (object[])brut){
       var ligne=b as object[];
       if(ligne==null||ligne.Length!=4||!ligne.All(t=>t is int&&(int)t>=0&&(int)t<=10000000))throw new IOException();
       liste.Add(ligne.Cast<int>().ToArray());
     }
     o.Add("serie",liste);return o;
   }
   void Traiter(D d){
     string k=Texte(d,"type");
     if(k=="controle"){Ecrire(new {type="echo",n=Entier(d,"n",int.MaxValue)});return;}
     if(k=="echo"){
       int n=Entier(d,"n",int.MaxValue);
       long q=Interlocked.Read(ref envoi);
       if(n==q&&q>=0)Etat("latence",new {ms=Math.Round(Math.Max(0,(double)horloge.ElapsedTicks*1000/Stopwatch.Frequency-Interlocked.Read(ref derniereMesure)*.001),2)});
       return;
     }
     if(k=="fiche"){Etat("distant",Fiche(d));return;}
     if(Serveur&&k=="lot"){
       long maintenant=horloge.ElapsedMilliseconds;
       if(maintenant-dernierJob<4500||Interlocked.CompareExchange(ref epreuve,1,-1)!=-1)throw new IOException();
       dernierJob=maintenant;Etat("calcul",null);return;
     }
     if(!Serveur&&k=="resultat"){
       var q=Resultat(d);int i=(int)q["k"];
       if(i!=Interlocked.CompareExchange(ref epreuve,i==5?-1:i+2,i))throw new IOException();
       Etat("resultat",q);return;
     }
     throw new IOException();
   }
   private void Envoyer(object data){
     if(!Joint||Clos)return;
     Task.Run(delegate{try{Ecrire(data);}catch{Fin("Le second PC a fermé la connexion.");}});
   }
   internal void Pulsation(D etat){
     if(!Joint||Clos)return;
     var info=Fiche(etat);info.Add("type","fiche");Envoyer(info);
     long n=horloge.ElapsedMilliseconds%int.MaxValue;
     Interlocked.Exchange(ref envoi,n);
     Interlocked.Exchange(ref derniereMesure,(long)(horloge.ElapsedTicks*1000000.0/Stopwatch.Frequency));
     Envoyer(new {type="controle",n=(int)n});
   }
   internal void Calculer(){
     if(!Serveur&&Joint&&Interlocked.CompareExchange(ref epreuve,1,-1)==-1)Envoyer(new {type="lot"});
   }
   internal void Retour(D source){
     if(!Serveur||!Joint||Clos)return;
     D fiche=Resultat(source);int i=(int)fiche["k"];
     if(i!=Interlocked.CompareExchange(ref epreuve,i==5?-1:i+2,i))throw new IOException();
     fiche.Add("type","resultat");
     try{Ecrire(fiche);}catch{Fin("Retour interrompu.");}
   }
   void Fermer(){
     try{if(ecoute!=null)ecoute.Stop();}catch{}
     try{if(tcp!=null)tcp.Close();}catch{}
     try{if(flux!=null)flux.Dispose();}catch{}
     try{if(identite!=null)identite.Dispose();}catch{}
     try{if(cle!=null)cle.Dispose();}catch{}
     try{if(delai!=null)delai.Dispose();}catch{}
   }
   void Fin(string raison){
     if(Interlocked.Exchange(ref deja,1)!=0)return;
     Clos=true;Joint=false;try{accord.Set();}catch(ObjectDisposedException){}Fermer();
     publier(this,"fini",raison);
   }
   public void Dispose(){Fin("");}
 }
}
