using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows.Forms;
using D = System.Collections.Generic.Dictionary<string,object>;
namespace Duo {
 internal sealed class Systeme {
   static string Nettoyer(string x){
     string s=Regex.Replace(x??"",@"[\x00-\x1f<>]+"," ").Trim();
     return s.Length<=105?s:s.Substring(0,105);
   }
   static string Donnee(string table,string colonne,string filtre){
     try{
       using(var r=new ManagementObjectSearcher("SELECT "+colonne+" FROM "+table+filtre))
       using(var liste=r.Get()){
          return Nettoyer(String.Join(" • ",liste.Cast<ManagementObject>().Select(z=>Convert.ToString(z[colonne])).Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct()));
       }
     }catch{return "";}
   }
   readonly Graphiques graphiques=new Graphiques();
   internal string modele,cpu,gpu,systeme,bus,version;
   internal string Moonlight,Sunshine;
   internal void Detecter(){
     var pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
     // Utiliser uniquement le dossier d’installation standard.
     Moonlight=Path.Combine(pf,@"Moonlight Game Streaming\Moonlight.exe");
     if(!File.Exists(Moonlight))Moonlight="";
     Sunshine=Path.Combine(pf,@"Sunshine\sunshine.exe");
     if(!File.Exists(Sunshine))Sunshine="";
     modele=Donnee("Win32_ComputerSystem","SystemFamily","");
     if(modele==""||modele=="Default string")modele=Donnee("Win32_ComputerSystem","Model","");
     if(modele=="")modele=Nettoyer((string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS","SystemFamily","PC Windows"));
     cpu=Nettoyer((string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",""));
     if(cpu=="")cpu=Donnee("Win32_Processor","Name","");
     gpu=Donnee("Win32_VideoController","Name","");
     version=Donnee("Win32_VideoController","DriverVersion","");
     systeme=Donnee("Win32_OperatingSystem","Caption","").Replace("Microsoft ","");
     if(systeme=="")systeme="Windows "+(Environment.OSVersion.Version.Build>=22000?"11":"10");
     var ports=Donnee("Win32_PnPEntity","Name"," WHERE Name LIKE '%USB4%' OR Name LIKE '%Thunderbolt%'");
     bus=ports.Contains("USB4")?"USB4 détecté":ports.Contains("Thunderbolt")?"Thunderbolt détecté":"Port à vérifier";
     GetSystemTimes(out inactif,out noyau,out usager);
   }
   long inactif,noyau,usager;
   int precedent=0;
   [StructLayout(LayoutKind.Sequential)] struct Memoire {
     internal uint longueur,charge;internal ulong total,libre,page,pageLibre,virtuel,virtuelLibre,reserve;
   }
   [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memoire etat);
   [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long inactif,out long noyau,out long usager);
   internal D Lecture(){
     var m=new Memoire();m.longueur=(uint)Marshal.SizeOf(m);GlobalMemoryStatusEx(ref m);
     long a,b,c;GetSystemTimes(out a,out b,out c);
     var total=b-noyau+c-usager;
     if(total>0)precedent=(int)Math.Max(0,Math.Min(100,Math.Round(100.0-100.0*(a-inactif)/total)));
     inactif=a;noyau=b;usager=c;
     var p=SystemInformation.PowerStatus;
     var fiche=new D{{"version",version},{"modele",modele},{"cpu",cpu},{"gpu",gpu},{"systeme",systeme},{"bus",bus},
       {"memoire",(int)(m.total>>20)},{"libre",(int)(m.libre>>20)},{"charge",precedent},
       {"coeurs",Environment.ProcessorCount},{"batterie",(p.BatteryChargeStatus&BatteryChargeStatus.NoSystemBattery)!=0?101:(int)Math.Max(0,Math.Min(101,Math.Round(100*p.BatteryLifePercent)))},{"secteur",p.PowerLineStatus==PowerLineStatus.Online?1:0}};
     graphiques.Ajouter(fiche);
     return fiche;
   }
   internal void Ouvrir(string nom){
     string cible="";
     switch(nom){
       case "client":cible=Moonlight!=""?Moonlight:"https://moonlight-stream.org/";break;
       case "hote":cible=Sunshine==""?"https://github.com/SunshineStream/Sunshine/releases/latest":"https://localhost:47990/";break;
       case "aide":cible="https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide";break;
       case "mesures":cible="https://github.com/moonlight-stream/moonlight-docs/wiki/Frequently-Asked-Questions";break;
       case "manuel":cible="https://docs.lizardbyte.dev/projects/sunshine/latest/md_docs_2getting__started.html";break;
       default:return;
     }
     Process.Start(new ProcessStartInfo(cible){UseShellExecute=true,WorkingDirectory=Path.IsPathRooted(cible)?Path.GetDirectoryName(cible):AppDomain.CurrentDomain.BaseDirectory});
   }
 }
}
