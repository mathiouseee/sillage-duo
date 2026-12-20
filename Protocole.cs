using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string,object>;
namespace Duo {
 internal static class Protocole {
   static int activation,mesure,calcul,retour,info,fini;
   static Exception erreur;
   static Canal a,b;
   static D fiche=new D{{"modele","Essai"},{"version","0.2"},{"dediee",1200},{"partagee",45},{"graph",50},{"enc",11},{"dec",22},{"compteurs",1},{"cpu","Local"},{"gpu","Local"},{"systeme","Windows"},{"bus","Test"},
      {"memoire",8192},{"libre",4096},{"charge",30},{"coeurs",2},{"batterie",100},{"secteur",1}};
   static readonly ManualResetEvent signal=new ManualResetEvent(false);
   static bool refus;
   static object[] fiches;
   static void Controle(bool oui,string s){if(!oui)throw new Exception(s);}
   static void Ev(Canal c,string k,object data){
    try{
     if(k=="invitation"){
       string code=(string)data.GetType().GetProperty("code").GetValue(data,null);
       Controle(code.Length==32,"Invitation");
       if(refus)code=(code[0]=='A'?"B":"A")+code.Substring(1);
       b.Demarrer("127.0.0.1",code);
     }
     if(k=="autoriser"){
       Controle(!refus&&activation==0&&info==0,"Consentement");c.Accepter();
     }
     if(k=="joint"){
       Controle(!refus,"Faux code accepté");
       Interlocked.Increment(ref activation);c.Pulsation(fiche);
       if(!c.Serveur)c.Calculer();
     }
     if(k=="distant")Interlocked.Increment(ref info);
     if(k=="latence")Interlocked.Increment(ref mesure);
     if(k=="calcul"){
       Controle(c.Serveur,"Sens");Interlocked.Increment(ref calcul);
       for(int i=1;i<6;i+=2)c.Retour((D)fiches[i]);
     }
     if(k=="resultat"){
       Controle(!c.Serveur&&((int)((D)data)["k"])==retour*2+1,"Ordre");
       Interlocked.Increment(ref retour);
     }
     if(k=="fini"&&(string)data!=""){
       if(refus){if(Interlocked.Increment(ref fini)==2)signal.Set();}
       else throw new Exception("Liaison "+(string)data);
     }
     if(activation==2&&mesure==2&&info==2&&calcul==1&&retour==3)signal.Set();
    }catch(Exception e){erreur=e;signal.Set();}
   }
   static int Main(){
    try{
     foreach(string ip in new[]{"203.0.113.42","0.0.0.0","255.255.255.255","192.168.3.255","localhost","172.32.0.1","::1","10.55.3.4:30","192.168.1.1/home","100.128.0.1","100.63.255.1"})Controle(!Canal.Locale(ip),"Adresse");
     foreach(string ip in new[]{"10.0.1.6","172.16.0.7","192.168.43.5","169.254.9.9","100.117.143.70","100.64.0.1"})Controle(Canal.Locale(ip),"Adresse LAN");
     fiches=(object[])new JavaScriptSerializer().DeserializeObject(File.ReadAllText("dist/comparatif.json"));
     var mal=new D((D)fiches[0]);mal["k"]=7;
     bool ok=false;try{Canal.Resultat(mal);}catch(IOException){ok=true;}
     Controle(ok,"Hors limites");
     foreach(bool r in new[]{true,false}){
       refus=r;signal.Reset();
       a=new Canal(true,"127.0.0.1",Ev);b=new Canal(false,"127.0.0.1",Ev);
       try{
        a.Demarrer("","");
        Controle(signal.WaitOne(23000),"Délai");
        if(erreur!=null)throw erreur;
        if(r)Controle(activation==0&&info==0,"Confidentialité");
        Console.WriteLine(r?"Code incorrect refusé avant les mesures":"Deux rôles sur la boucle locale, TLS, accord, deux télémétries et trois calculs validés");
       }finally{a.Dispose();b.Dispose();}
     }
     return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
   }
 }
}
