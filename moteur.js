'use strict'
// Une navette sur deux voies parallèles. Chaque scénario utilise la même
// demande par seconde. Seuls changent le matériel et la fréquence souhaitée.
const JOUR = 86400
const DISTANCE = 18000
const HORIZON = 4 * JOUR
const TIRAGES = 12
const INTERVALLES = [180, 360, 600]
const TYPES = [
  {vitesse: 135, places: 420, acceleration: 1.08, parc: 6, tarif: 3, coutKm: 7},
  {vitesse: 216, places: 308, acceleration: 0.84, parc: 5, tarif: 5, coutKm: 11}
]

function profil(k) {
  if (!Number.isInteger(k) || k < 0 || k >= 6) throw Error('Scénario inconnu')
  const rame = TYPES[k % 2]
  const v = rame.vitesse / 3.6
  // Accélération et freinage symétriques. Sur cette distance les deux
  // rames ont assez de voie pour atteindre leur vitesse de pointe.
  const trajet = Math.ceil(DISTANCE / v + v / rame.acceleration)
  const demiTour = 75
  const rotation = 2 * (trajet + demiTour)
  const cadence = Math.max(INTERVALLES[k >> 1], Math.ceil(rotation / rame.parc))
  return {...rame, trajet, cadence, demiTour}
}

// En millionièmes de voyageur par seconde. Les pointes du matin et du soir
// sont inversées sur l'autre rive. Le faible service de nuit reste continu.
function flux(h, retour) {
  const jour = h >= 5*3600 && h < 23*3600
  const pic = t => Math.max(0, 3600 - Math.abs(h - t*3600))
  return (jour ? 240000 : 10000) + pic(8)*(retour ? 180 : 1080) +
    pic(18)*(retour ? 1080 : 180) + pic(13)*165
}

function tirage(graine) {
  let x = graine >>> 0
  return () => {
    x ^= x << 13
    x ^= x >>> 17
    x ^= x << 5
    return (x >>> 0) % 1000000
  }
}

function rive(rame, retour, graine, heures) {
  const hasard = tirage(graine)
  const file = new Int32Array(2 * JOUR)
  const arrivées = new Int32Array(rame.trajet+1)
  let tête = 0, fin = 0, montées = 0, attente = 0, arrivés = 0, départs = 0
  let départ = retour ? rame.trajet + rame.demiTour : 0
  for (let t = 0; t < HORIZON; t++) {
    const demande = flux(t % JOUR, retour)
    const n = Math.floor(demande / 1000000) + (hasard() < demande % 1000000 ? 1 : 0)
    if (fin - tête + n > file.length) throw Error('File saturée')
    for (let i=0; i<n; i++) file[fin++ % file.length] = t
    const index = t % arrivées.length
    if (t >= JOUR) arrivés += arrivées[index]
    arrivées[index] = 0
    if (t === départ) {
      // Un voyageur peut renoncer au bout de 30 minutes. Les autres
      // montent dans leur ordre d'arrivée jusqu'à la capacité de la rame.
      while (tête < fin && t-file[tête % file.length] > 1800) tête++
      const embarqués = Math.min(rame.places, fin-tête)
      let somme = 0
      for (let i=0; i<embarqués; i++) somme += t-file[tête++ % file.length]
      if (t >= JOUR) {
        montées += embarqués
        attente += somme
        départs++
        arrivées[(t+rame.trajet) % arrivées.length] = embarqués
      }
      départ += rame.cadence
    }
    if (t >= JOUR && (t+1) % 3600 === 0) {
      const h = heures[(t+1-JOUR) / 3600 - 1]
      h[1] += montées
      h[2] += attente
      h[3] += arrivés
    }
  }
  return départs
}

function simuler(k) {
  const début = performance.now()
  const rame = profil(k)
  const serie = Array.from({length:72}, (_, i) => [(i+1)*3600, 0, 0, 0])
  let départs = 0
  for (let j=0; j<TIRAGES; j++) {
    départs += rive(rame, false, 4079 + 17*j, serie)
    départs += rive(rame, true, 6719 + 31*j, serie)
  }
  for (const h of serie) {
    h[2] = h[1] ? Math.round(h[2] * 10 / h[1]) : 0
    h[1] = Math.round(h[1] / TIRAGES)
    h[3] = Math.round(h[3] / TIRAGES)
  }
  const [,monte,attente,arrive] = serie[71]
  return {k, ms:Math.round(performance.now()-début), cadence:rame.cadence,
    vitesse:rame.vitesse, places:rame.places, monte, arrive, attente,
    recette:monte*rame.tarif, cout:départs/TIRAGES * (DISTANCE/1000) * rame.coutKm, serie}
}

if (typeof self !== 'undefined') {
  self.onmessage = ({data}) => {
    try { self.postMessage(simuler(data)) }
    catch { self.postMessage({erreur:true}) }
  }
}
if (typeof module !== 'undefined') module.exports = {simuler, profil}
