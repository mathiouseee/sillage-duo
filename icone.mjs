// Icône du programme dessinée d'après les deux courbes de son en-tête.
// ICO en BGRA non compressé, sans outil de dessin externe.
import fs from 'node:fs'
const étapes=[16,24,32,48,64,128]
const points=[[4,28],[16,8]]
function courbe(a,b,d){
  const c=points.at(-1)
  for(let i=1;i<=22;i++){
    const u=i/22,v=1-u
    points.push(c.map((x,k)=>v**3*x+3*v*v*u*a[k]+3*v*u*u*b[k]+u**3*d[k]))
  }
}
courbe([21,0],[32,2],[32,11])
courbe([32,15],[29,18],[26,20])
points.push([19,25])
const segments=points.slice(1).map(([x,y],i)=>{
  const [u,v]=points[i],a=x-u,b=y-v
  return [u,v,a,b,1/(a*a+b*b)]
})
function présent(x,y){
  for(const [u,v,a,b,w] of segments){
    const dx=x-u,dy=y-v,t=Math.min(1,Math.max(0,(a*dx+b*dy)*w))
    if((dx-t*a)**2+(dy-t*b)**2<=3.35)return true
  }
  return false
}
function bitmap(n){
  const plan=Buffer.alloc(40+n*n*4+4*Math.ceil(n/32)*n)
  plan.writeUInt32LE(40,0)
  plan.writeUInt32LE(n,4)
  plan.writeUInt32LE(2*n,8)
  plan.writeUInt16LE(1,12)
  plan.writeUInt16LE(32,14)
  plan.writeUInt32LE(n*n*4,20)
  for(let j=0;j<n;j++)for(let i=0;i<n;i++){
    const rgb=[0,0,0]
    let m=0
    for(let a=0;a<4;a++)for(let b=0;b<4;b++){
      const x=(i+.125+.25*a)*48/n-3,y=(j+.125+.25*b)*48/n-5
      const u=Math.max(0,Math.abs(x-21)-13),v=Math.max(0,Math.abs(y-19)-13)
      if(u*u+v*v>100)continue
      const couleur=présent(x,y)?[255,221,145]:présent(42-x,38-y)?[120,191,255]:[29,21,11]
      for(let k=0;k<3;k++)rgb[k]+=couleur[k]
      m++
    }
    const p=40+((n-j-1)*n+i)*4
    if(m)for(let k=0;k<3;k++)plan[p+k]=Math.round(rgb[k]/m)
    plan[p+3]=Math.round(m*255/16)
  }
  return plan
}
const entête=Buffer.alloc(6+étapes.length*16)
entête.writeUInt16LE(1,2)
entête.writeUInt16LE(étapes.length,4)
let pos=entête.length
const paquets=étapes.map((n,i)=>{
  const a=bitmap(n)
  const p=6+16*i
  entête[p]=entête[p+1]=n
  entête.writeUInt16LE(1,p+4)
  entête.writeUInt16LE(32,p+6)
  entête.writeUInt32LE(a.length,p+8)
  entête.writeUInt32LE(pos,p+12)
  pos+=a.length
  return a
})
fs.writeFileSync('dist/Duo.ico',Buffer.concat([entête,...paquets]))
