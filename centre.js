'use strict'
// Seuls les contrôles de cette page émettent les commandes bornées de l’application.
const $=id=>document.getElementById(id)
const écrire=(id,val)=>{$(id).textContent=val}
const montrer=(id,oui)=>{$(id).hidden=!oui}
const nav=[...document.querySelectorAll('nav button')]
const formater=(n,chiffres=0)=>Number(n).toLocaleString('fr-FR',{minimumFractionDigits:chiffres,maximumFractionDigits:chiffres})
const gigas=m=>formater(m/1024,1)+' Go'
const pct=t=>t>100?'—':t+' %'
const émettre=(action,options={})=>window.chrome.webview.postMessage({action,...options})
const presser=(id,oui)=>$(id).setAttribute('aria-pressed',String(oui))
const afficher=p=>{
 if(!nav.some(b=>b.dataset.onglet===p))return
 nav.forEach(b=>{
  const actif=b.dataset.onglet===p
  b.setAttribute('aria-pressed',String(actif))
  montrer(b.dataset.onglet,actif)
 })
 window.scrollTo(0,0)
}
nav.forEach(b=>b.onclick=()=>afficher(b.dataset.onglet))
document.querySelectorAll('[data-outil]').forEach(b=>b.onclick=()=>émettre('ouvrir',{outil:b.dataset.outil}))
const mémoires={local:[],distant:[]},départs={local:0,distant:0}
function structure(qui){
 const box=$(qui)
 box.className='panneau machine'
 const v=(nom,tag='span')=>'<'+tag+' id="'+qui+nom+'"></'+tag+'>'
 const ligne=(lib,prop)=>'<div><dt>'+lib+'</dt>'+v(prop,'dd')+'</div>'
 const mesure=(lib,n)=>'<div><span>'+lib+'</span>'+v(n,'b')+'<svg viewBox="0 0 170 36" preserveAspectRatio="none" aria-hidden="true"><path id="'+qui+n+'Courbe" vector-effect="non-scaling-stroke"/></svg></div>'
 const stat=(nom,t)=>'<div class="stat"><span>'+nom+'</span>'+v(t,'b')+'</div>'
 box.innerHTML='<div class="rang"><div><div class="role">'+(qui==='local'?'Ce PC':'Second PC')+'</div><h2 class="selection" id="'+qui+'modele">Identification…</h2></div><div class="source" id="'+qui+'aliment"></div></div>'+
  '<dl class="caracteristiques">'+ligne('Graphismes','gpu')+ligne('Processeur','cpu')+'</dl>'+
  '<div class="chiffres">'+mesure('Processeur','charge')+mesure('Graphismes','graph')+mesure('Mémoire vive','ram')+'</div>'+
  '<div class="memoire">'+stat('RAM disponible','dispo')+stat('Mémoire GPU dédiée / partagée','dediee')+stat('Encodage / décodage vidéo','video')+'</div>'+
  '<details><summary>Détails du poste et des mesures</summary><dl>'+ligne('Windows','systeme')+ligne('Pilote vidéo','version')+ligne('Connexion','bus')+ligne('Processeurs logiques','coeurs')+ligne('Mémoire graphique partagée utilisée','partagee')+'</dl>'+
  '<p>La charge graphique correspond au moteur le plus sollicité que Windows signale. Les mémoires graphiques sont mesurées sur l’ensemble des cartes de ce PC. Un tiret indique une valeur indisponible.</p></details>'
}
structure('local')
structure('distant')
function mesures(qui,d){
 for(const prop of ['modele','gpu','cpu','systeme','coeurs','version','bus'])écrire(qui+prop,d[prop]||'—')
 écrire(qui+'aliment',(d.secteur?'Secteur':'Sur batterie')+(d.batterie<=100?'  ·  '+d.batterie+' %':''))
 écrire(qui+'dispo',d.memoire?gigas(d.libre)+' / '+gigas(d.memoire):'—')
 écrire(qui+'partagee',d.compteurs?gigas(d.partagee):'—')
 écrire(qui+'dediee',d.compteurs?gigas(d.dediee)+' / '+gigas(d.partagee):'—')
 écrire(qui+'video',pct(d.enc)+'  /  '+pct(d.dec))
 if(!départs[qui])départs[qui]=Date.now()
 const préparationGPU=d.graph===101&&Date.now()-départs[qui]<11000
 if(préparationGPU)écrire(qui+'video','Mesure en cours…')
 const q=mémoires[qui],val={charge:d.charge,graph:d.graph,ram:d.memoire?Math.round(100*(1-d.libre/d.memoire)):101}
 q.push(val)
 if(q.length>40)q.shift()
 for(const k of Object.keys(val)){
  écrire(qui+k,k==='graph'&&préparationGPU?'…':pct(val[k]))
  let chemin='',relier=false
  for(let i=0;i<q.length;i++){
   if(q[i][k]<=100){
    chemin+=(relier?'L':'M')+((40-q.length+i)*169/39).toFixed(2)+' '+(34-q[i][k]*.32).toFixed(2)
    relier=true
   }else relier=false
  }
  $(qui+k+'Courbe').setAttribute('d',chemin)
 }
 if(qui==='distant')montrer('distant',true)
}
let préparation=false,joint=false,serveur=false,premier=true,informations={},expiration=0
function erreur(t=''){
 montrer('erreur',!!t);écrire('erreur',t)
}
function état(txt,mode){
 écrire('etat',txt)
 document.body.classList.toggle('connecte',mode===2)
 document.body.classList.toggle('attente',mode===1)
}
function saisir(){
 const réseau=$('interface').value
 const code=$('code').value.toUpperCase().replace(/[\s-]/g,'')
 const ip=$('adresse').value.trim()
 $('joindre').disabled=!réseau||!/^[0-9A-F]{32}$/.test(code)||!/^\d{1,3}(\.\d{1,3}){3}$/.test(ip)||préparation||testActif()
 $('attendre').disabled=!réseau||préparation||testActif()
}
function côté(isServeur){
 if(préparation||joint)return
 serveur=isServeur
 presser('piloter',!serveur);presser('inviter',serveur)
 montrer('client',!serveur);montrer('serveur',serveur)
 écrire('infoLien',serveur?'Laisse ce PC calculer les trois trajets express.':'Sur le second PC, choisis « Partager le calcul » puis « Créer une invitation ».')
 erreur();saisir()
}
function cartes(d){
 informations=d
 const liste=$('interface'),ancienne=liste.value
 liste.replaceChildren()
 for(const m of d.cartes)liste.add(new Option(m.type+'  ·  '+m.ip,m.ip))
 if(d.cartes.some(m=>m.ip===ancienne))liste.value=ancienne
 if(!d.cartes.length)liste.add(new Option('Aucun réseau disponible',''))
 liste.disabled=!d.cartes.length
 montrer('aucun',!d.cartes.length)
 $('adresse').disabled=$('code').disabled=!d.cartes.length
 écrire('version','SILLAGE DUO   /   0.2.0   ·   '+d.moteur)
 écrire('moonlight',d.client?'Ouvrir Moonlight':'Télécharger Moonlight ↗')
 écrire('sunshine',d.hote?'Ouvrir Sunshine sur ce PC ↗':'Télécharger Sunshine ↗')
 if(premier){premier=false;côté(false)}
 saisir()
}
function attente(){
 préparation=true
 $('actualiser').disabled=true
 état('Connexion',1);erreur()
 montrer('preparer',false);montrer('liaison',true)
 for(const i of ['actif','invitation','confirmation'])montrer(i,false)
 écrire('titreLien',serveur?'Préparation du code':'Connexion en cours')
 écrire('infoLien','Vérification de la liaison locale…')
 écrire('quitter','Annuler');écrire('latence','—')
}
function temps(){
 const n=Math.max(0,Math.ceil((expiration-Date.now())/1000))
 écrire('infoLien','Saisis ces informations sur le premier PC. Code valable encore '+Math.floor(n/60)+' min '+String(n%60).padStart(2,'0')+' s.')
}
let minuteur=0
function invitation(d){
 montrer('invitation',true)
 écrire('titreLien','Invitation prête')
 écrire('ipLocal',d.ip)
 écrire('cle',d.code.match(/.{4}/g).join(' '))
 expiration=Date.now()+240000;temps();minuteur=setInterval(temps,1000)
}
function confirmer(d,accepter){
 clearInterval(minuteur)
 montrer('invitation',false);écrire('cle','')
 montrer('confirmation',true);montrer('accepter',accepter)
 écrire('titreLien',accepter?'Vérifier le premier PC':'Confirmer sur le second PC')
 écrire('infoLien',(accepter?'Demande de ':'En attente sur ')+d.ip+' · Confirme la liaison dans les 90 secondes ou annule.')
 écrire('chiffres',String(d.verification).replace(/^(...)/,'$1 '))
}
function connecter(d){
 clearInterval(minuteur)
 préparation=false;joint=true;serveur=d.serveur
 $('accepter').disabled=false
 état('PC reliés',2)
 for(const k of ['invitation','confirmation'])montrer(k,false)
 montrer('actif',true)
 écrire('chiffres','');écrire('cle','')
 écrire('titreLien','Liaison établie')
 écrire('infoLien','Poste distant  ·  '+d.ip)
 écrire('quitter','Déconnecter')
 écrire('sens',serveur?'Calcul partagé':'Pilotage local')
 const m=informations.cartes.find(a=>a.ip===$('interface').value)
 écrire('typeLien',m?m.type+(m.debit?' · '+formater(m.debit)+' Mb/s annoncés':''):'Local')
 écrire('bas','Liaison locale   /   TCP '+informations.port)
 mettreÀJour()
}
function fermer(raison){
 clearInterval(minuteur)
 const étaitServeur=serveur
 préparation=false;joint=false;état('Local',0)
 montrer('distant',false);mémoires.distant.length=0;départs.distant=0
 écrire('cle','');écrire('chiffres','');écrire('ipLocal','')
 écrire('bas','Aucune liaison')
 $('code').value=''
 $('actualiser').disabled=false;$('accepter').disabled=false
 montrer('preparer',true);montrer('liaison',false)
 écrire('titreLien','Relier les deux PC')
 côté(serveur)
 erreur(raison)
 interrompreDuo(étaitServeur)
 mettreÀJour()
}
$('adresse').oninput=$('code').oninput=$('interface').onchange=saisir
$('piloter').onclick=()=>côté(false)
$('inviter').onclick=()=>côté(true)
$('actualiser').onclick=()=>émettre('actualiser')
$('attendre').onclick=()=>{
 if(!serveur)return
 attente();émettre('attendre',{local:$('interface').value})
}
$('joindre').onclick=()=>{
 if(serveur)return
 attente();émettre('joindre',{local:$('interface').value,ip:$('adresse').value.trim(),code:$('code').value})
 $('code').value=''
}
$('code').onkeydown=e=>{if(e.key==='Enter')$('joindre').click()}
$('accepter').onclick=()=>{$('accepter').disabled=true;émettre('accepter')}
$('quitter').onclick=()=>émettre('quitter')
$('versCalcul').onclick=()=>afficher('simulation')

// Chaque poste exécute un scénario à la fois sur un tracé fictif identique.
let calcul=null,dernier=0,prochainLot=0,idCourbe=-1
let résultats=Array(6).fill(null),provenance=Array(6).fill(null)
let contributions=0
const testActif=()=>calcul!==null
const typeTrain=i=>i%2?'Express':'Régional'
const nombre=()=>résultats.filter(Boolean).length
const places=[180,360,600]
function mettreÀJour(){
 const pair=joint&&serveur
 $('calculer').disabled=pair||préparation||testActif()||Date.now()<prochainLot
 écrire('libelleCalcul',pair?'Piloté depuis le premier PC':testActif()?'Calcul en cours…':préparation?'Connexion en cours…':Date.now()<prochainLot?'Nouvel essai dans un instant':joint?'Répartir sur les deux PC':'Lancer les six essais')
 écrire('repartition',nombre()?contributions+' à distance   /   '+(nombre()-contributions)+' ici':pair?'3 express ici':joint?'3 sur chaque PC':'Sur ce PC')
 écrire('regle',pair?'Le premier PC commande les essais. Les trois parcours express sont calculés ici puis renvoyés au premier PC.':joint?'Ce PC simule les trois dessertes régionales. Le second calcule les express. Si la liaison est interrompue, ce PC termine les essais manquants.':'Duo calcule les six cas sur ce PC. Pour répartir le travail, relie les postes dans le premier onglet. Les six scénarios utilisent une demande fictive de voyageurs.')
 saisir()
}
function svg(n,attrs={},texte=''){
 const e=document.createElementNS('http://www.w3.org/2000/svg',n)
 for(const[k,v]of Object.entries(attrs))e.setAttribute(k,String(v))
 if(texte)e.textContent=texte
 return e
}
function courbes(){
 const figure=$('graphe')
 figure.replaceChildren()
 const présents=résultats.filter(Boolean)
 montrer('vide',!présents.length)
 const max=Math.max(100,Math.ceil(Math.max(0,...présents.map(r=>r.monte))/100)*100)
 const x=i=>48+890*i/72,y=v=>151-138*v/max
 for(let i=0;i<=4;i++){
  const n=Math.round(max*i/4)
  figure.append(svg('path',{class:'axe',d:'M48 '+y(n)+'H938'}))
  if(présents.length)figure.append(svg('text',{x:38,y:y(n)+4,'text-anchor':'end'},String(n)))
 }
 for(let i=0;i<=3;i++){
  const xx=x(i*24)
  figure.append(svg('path',{class:'axe',d:'M'+xx+' 13V151','stroke-dasharray':'4 6'}))
  if(présents.length&&i<3)figure.append(svg('text',{x:xx+148,y:172,'text-anchor':'middle'},'Jour '+(i+1)))
 }
 for(const r of présents.sort((a,b)=>Number(a.k===idCourbe)-Number(b.k===idCourbe))){
  const k=r.k
  const p='M48 151'+r.serie.map((l,i)=>'L'+x(i+1).toFixed(2)+' '+y(l[1]).toFixed(2)).join('')
  const trait=svg('path',{d:p,stroke:k%2?'#ffbf78':'#84d5f9','stroke-width':idCourbe===k?3:1.75,opacity:idCourbe===-1||k===idCourbe?1:.21,'stroke-dasharray':['none','8 4','2 4'][k>>1]})
  trait.append(svg('title',{},typeTrain(k)+'  ·  '+r.cadence+' s  ·  '+r.monte+' montées'))
  figure.append(trait)
 }
}
function commenter(){
 const r=résultats[idCourbe]
 const résumé='Les deux gares suivent la même demande pendant trois jours après une journée de mise en service.'
 if(r)écrire('conclusion',typeTrain(r.k)+'   ·   Départ demandé toutes les '+places[r.k>>1]+' s, obtenu toutes les '+r.cadence+' s. '+r.places+' places, exploitation estimée à '+formater(r.cout)+' €. Calcul en '+formater(r.ms)+' ms sur '+(provenance[r.k]==='Ici'?'ce PC.':'le second PC.'))
 else if(nombre()){
  const meilleur=résultats.filter(Boolean).sort((a,b)=>a.attente-b.attente||b.monte-a.monte)[0]
  écrire('conclusion',(!testActif()&&nombre()===6?'Attente moyenne la plus courte   ·   '+typeTrain(meilleur.k)+' toutes les '+meilleur.cadence+' s, soit '+formater(meilleur.attente/10,1)+' s d’attente. ':résumé+' ')+'Clique sur le nom d’un train pour isoler sa courbe.')
 }else écrire('conclusion',résumé+' Les départs et les temps d’attente sont exprimés en secondes de simulation.')
}
function tableau(){
 const bloc=$('mesures')
 for(let i=0;i<6;i++){
  if(!bloc.rows[i]){
   const ligne=bloc.insertRow()
   const b=document.createElement('button')
   b.textContent=typeTrain(i)
   b.title='Départ demandé toutes les '+places[i>>1]+' s'
   b.setAttribute('aria-label',typeTrain(i)+', départ demandé toutes les '+places[i>>1]+' secondes')
   b.onclick=()=>{idCourbe=idCourbe===i?-1:i;tableau()}
   ligne.insertCell().append(b)
   for(let j=1;j<=6;j++)ligne.insertCell()
  }
  const r=résultats[i],ligne=bloc.rows[i],b=ligne.querySelector('button')
  b.disabled=!r;b.setAttribute('aria-pressed',String(i===idCourbe))
  ligne.classList.toggle('choisi',i===idCourbe)
  const vals=r?[r.cadence+' s',r.vitesse+' km/h',formater(r.monte),formater(r.attente/10,1)+' s',formater(r.recette)+' €',provenance[i]]:
   ['≈ '+places[i>>1]+' s','—','—','—','—',provenance[i]||'—']
  vals.forEach((v,j)=>ligne.cells[j+1].textContent=v)
 }
 courbes();commenter();mettreÀJour()
}
function finir(info){
 const c=calcul
 if(c){
  clearTimeout(c.surveillance);clearTimeout(c.rappel)
  if(c.worker)c.worker.terminate()
  écrire('duree',formater((performance.now()-c.début)/1000,2)+' s écoulées')
 }
 calcul=null;écrire('avance',info);tableau()
}
function mémoriser(q,distant){
 const c=calcul
 if(!c||!q||!Number.isInteger(q.k)||q.k<0||q.k>5||résultats[q.k])return
 if(distant&&(!c.duo||q.k%2!==1||c.hôte))return
 résultats[q.k]=q
 if(distant)contributions++
 provenance[q.k]=distant?'Second PC':'Ici'
 if(c.hôte)émettre('retour',{resultat:q})
 if(nombre()===(c.hôte?3:6)){
  dernier=c.numéro;finir(c.hôte?'3 express renvoyés':c.reprise?'6 essais · reprise locale':'6 essais terminés')
 }else{
  écrire('avance',nombre()+' / '+(c.hôte?3:6)+' essais')
  tableau()
 }
}
function suivant(c){
 if(c!==calcul||c.traité!==null)return
 if(c.file.length){
  const k=c.file.shift()
  c.traité=k;provenance[k]='Calcul…';tableau()
  clearTimeout(c.surveillance)
  c.surveillance=setTimeout(()=>échec(c),35000)
  c.worker.postMessage(k)
 }else if(!c.hôte&&nombre()<6){
  écrire('avance','Attente du second PC')
 }
}
function échec(c){
 if(c!==calcul)return
 if(c.hôte||c.duo)émettre('quitter')
 finir('Calcul interrompu · réessaie en local')
}
function interrompreDuo(étaitServeur){
 const c=calcul
 if(!c||!c.duo)return
 if(étaitServeur){finir('Partage arrêté');return}
 c.duo=false;c.reprise=true;clearTimeout(c.rappel)
 for(const i of [1,3,5])if(!résultats[i]){c.file.push(i);provenance[i]='Ici'}
 écrire('avance','Reprise sur ce PC')
 suivant(c);tableau()
}
function lancer(hôte=false){
 if(calcul||hôte!==!!(joint&&serveur)||préparation)return
 const c={hôte,duo:joint,numéro:dernier+1,début:performance.now(),traité:null,file:hôte?[1,3,5]:joint?[0,2,4]:[0,1,2,3,4,5]}
 calcul=c;idCourbe=-1;résultats.fill(null);provenance.fill(null);contributions=0
 écrire('duree','');écrire('avance','Préparation des quartiers')
 if(joint&&!hôte){
  prochainLot=Date.now()+5200
  setTimeout(mettreÀJour,5300)
  for(const k of [1,3,5])provenance[k]='Second PC'
  émettre('calcul')
  c.rappel=setTimeout(()=>{if(calcul===c&&c.duo)émettre('quitter')},50000)
 }
 try{
  c.worker=new Worker('moteur.js')
  c.worker.onerror=()=>échec(c)
  c.worker.onmessage=({data})=>{
   if(c!==calcul)return
   clearTimeout(c.surveillance)
   if(!data||data.erreur||data.k!==c.traité){échec(c);return}
   c.traité=null;mémoriser(data,false)
   suivant(c)
  }
  suivant(c)
 }catch{échec(c)}
}
$('calculer').onclick=()=>lancer()
window.chrome.webview.addEventListener('message',({data:{type,data}})=>{
 switch(type){
  case 'initial':cartes(data);break
  case 'local':mesures('local',data);break
  case 'distant':if(joint)mesures('distant',data);break
  case 'latence':if(joint)écrire('latence',formater(data.ms,1)+' ms');break
  case 'invitation':invitation(data);break
  case 'autoriser':confirmer(data,true);break
  case 'attente':confirmer(data,false);break
  case 'joint':connecter(data);break
  case 'fini':fermer(data);break
  case 'erreur':if(préparation){émettre('quitter');fermer(data)}else{afficher('postes');erreur(data)}break
  case 'calcul':lancer(true);break
  case 'resultat':mémoriser(data,true);break
 }
})
tableau()
émettre('pret')
