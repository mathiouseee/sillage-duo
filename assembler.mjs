import fs from 'node:fs'
import {fileURLToPath} from 'node:url'
import {createHash} from 'node:crypto'
import assert from 'node:assert/strict'
import {createRequire} from 'node:module'

process.chdir(fileURLToPath(new URL('.', import.meta.url)))
const {simuler,profil}=createRequire(import.meta.url)('./moteur.js')
const hash=data=>createHash('sha256').update(data).digest('hex')
const sortie='dist/Duo/Interface'
fs.mkdirSync(sortie,{recursive:true})

const fichiers=['moteur.js','index.html','duo.css','centre.js']
const empreintes=[]
for(const nom of fichiers){
  const script=fs.readFileSync(nom,'utf8').replaceAll('\r\n','\n')
  fs.writeFileSync(sortie+'/'+nom, script)
  empreintes.push('{"'+nom+'","'+hash(script)+'"}')
}
const id=hash('Duo/2\n'+fs.readFileSync(sortie+'/moteur.js','utf8'))
fs.writeFileSync('dist/Version.cs',
 'using System.Collections.Generic;\nnamespace Duo { internal static class Moteur {\n'+
 ' internal const string Id="'+id+'";\n'+
 ' internal static readonly Dictionary<string,string> Ressources=new Dictionary<string,string>{'+empreintes.join(',')+'};\n} }\n')
console.log('Duo 0.2.0 · simulation '+id.slice(0,8))

for(const k of [-1,6,2.4,null,'1',NaN]) assert.throws(()=>simuler(k))
const données=[]
for(let k=0;k<6;k++){
  const fiche=simuler(k)
  const p=profil(k)
  assert.equal(fiche.k,k)
  assert.equal(fiche.serie.length,72)
  assert(fiche.cadence*p.parc >= 2*(p.trajet+p.demiTour))
  assert(fiche.arrive>0&&fiche.monte>=fiche.arrive&&fiche.attente>0)
  assert.equal(fiche.recette,fiche.monte*p.tarif)
  for(const [nom,v] of Object.entries(fiche)){
    if(nom!=='serie')assert(Number.isInteger(v)&&v>=0&&v<=8000000,nom)
  }
  for(const [i,t] of fiche.serie.entries()){
    assert.equal(t[0],(i+1)*3600)
    assert(t[2]>=0&&t[2]<=18000)
    assert(t[1]>=t[3]&&t[1]>=(fiche.serie[i-1]?.[1]??0))
  }
  assert.deepEqual({...simuler(k),ms:0},{...fiche,ms:0})
  données.push(fiche)
  console.log(k,fiche.cadence,fiche.vitesse,fiche.monte,fiche.arrive,fiche.attente,fiche.recette,fiche.cout)
}
assert.equal(new Set(données.map(q=>q.monte)).size,6)
fs.writeFileSync('dist/comparatif.json',JSON.stringify(données))
