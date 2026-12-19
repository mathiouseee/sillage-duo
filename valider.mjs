import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
const d=process.argv[2]
const liste=fs.readdirSync(d).filter(f=>f.endsWith('-resultats.json'))
assert.equal(liste.length,1)
const référence=JSON.parse(fs.readFileSync('dist/comparatif.json','utf8'))
const cas=JSON.parse(fs.readFileSync(path.join(d,liste[0]),'utf8'))
assert.equal(cas.length,6)
for(const [i,t] of cas.entries()){
 assert(t.ms>=0)
 assert.deepEqual({...t,ms:0},{...référence[i],ms:0})
}
console.log('Six scénarios comparés à la référence locale · '+cas.reduce((t,q)=>t+q.serie.length,0)+' points de mesure strictement identiques.')
