// Compteurs matériels Windows. Les identifiants des processus et cartes
// restent dans cette classe et ne sortent jamais du poste.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using D = System.Collections.Generic.Dictionary<string,object>;
namespace Duo {
 internal sealed class Graphiques {
   private Dictionary<string,CounterSample> anciens=new Dictionary<string,CounterSample>();
   private int enCours;
   private int[] dernier={101,101,101,0,0,0};
   private int pauses;
   static int Quantite(InstanceDataCollection donnees){
     long n=0;
     foreach(InstanceData e in donnees.Values)if(e.RawValue>0)n+=e.RawValue;
     return (int)Math.Min(9999999,n>>20);
   }
   static int Pourcent(Dictionary<string,float> groupes,string genre){
     if(groupes.Count==0)return 101;
     float max=0;
     foreach(var p in groupes)if(genre==""||p.Key.EndsWith(genre,StringComparison.OrdinalIgnoreCase))max=Math.Max(max,p.Value);
     return Math.Max(0,Math.Min(100,(int)Math.Round(max)));
   }
   void Lire(){
     var info=new[]{101,101,101,0,0,0};
     try{
       var cat=new PerformanceCounterCategory("GPU Engine");
       var mesures=cat.ReadCategory()["utilization percentage"];
       var suivants=new Dictionary<string,CounterSample>();
       var groupes=new Dictionary<string,float>();
       foreach(InstanceData c in mesures.Values){
         string n=c.InstanceName;
         int i=n.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);
         if(i<0)continue;
         CounterSample m=c.Sample,dernierPas;
         suivants[n]=m;
         if(!anciens.TryGetValue(n,out dernierPas))continue;
         float usage=CounterSample.Calculate(dernierPas,m);
         if(float.IsNaN(usage)||float.IsInfinity(usage)||usage<0)continue;
         string g=n.Substring(i);
         // Tous les contextes d'un même moteur sont additionnés. La valeur
         // affichée correspond au plus occupé des moteurs physiques.
         float old;groupes.TryGetValue(g,out old);groupes[g]=old+usage;
       }
       anciens=suivants;
       info[0]=Pourcent(groupes,"");
       info[1]=Pourcent(groupes,"videoencode");
       info[2]=Pourcent(groupes,"videodecode");
     }catch{anciens.Clear();}
     try{
       var cat=new PerformanceCounterCategory("GPU Adapter Memory");
       var v=cat.ReadCategory();
       info[3]=Quantite(v["dedicated usage"]);info[4]=Quantite(v["shared usage"]);info[5]=1;
     }catch{}
     if(info[5]==0&&anciens.Count==0)pauses=18;
     Interlocked.Exchange(ref dernier,info);
   }
   internal void Ajouter(D d){
     var v=Interlocked.CompareExchange(ref dernier,null,null);
     d.Add("graph",v[0]);d.Add("enc",v[1]);d.Add("dec",v[2]);
     d.Add("dediee",v[3]);d.Add("partagee",v[4]);d.Add("compteurs",v[5]);
     if(Interlocked.CompareExchange(ref enCours,1,0)!=0)return;
     if(pauses>0){pauses--;Interlocked.Exchange(ref enCours,0);return;}
     Task.Run(delegate{try{Lire();}finally{Interlocked.Exchange(ref enCours,0);}});
   }
 }
}
