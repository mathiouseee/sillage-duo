# Sillage Duo

**Deux PC Windows sur le même réseau, un tableau de bord.**

Sillage Duo affiche la charge de chaque ordinateur et répartit six simulations ferroviaires entre les deux postes. Le premier PC pilote les essais. L’autre accepte l’invitation et exécute la moitié des scénarios. Si la liaison s’interrompt, le premier termine les calculs manquants.

[Découvrir Duo](https://sunward-cities.taile30f0d.ts.net/duo) · [Exemple de calcul](#le-train-des-deux-rives) · [Vérifications](#vérifications)

![Deux instances locales se partagent les six dessertes du train des deux rives](docs/simulations.png)

*Version 0.2.0 expérimentale. Capture d’un essai entre deux instances sur le même ordinateur. La liaison entre deux machines physiques reste à valider.*

## Trois usages

| Onglet | Ce que l’on peut faire |
| --- | --- |
| Postes | Suivre les charges CPU et GPU, la mémoire, l’alimentation et le temps aller-retour du réseau. Les compteurs disponibles dépendent de Windows et du pilote. |
| Jeu à distance | Retrouver les liens et les instructions de configuration de Sunshine sur l’hôte et Moonlight sur le client. Le jeu tourne sur l’hôte. |
| Simulations | Comparer les montées, les temps d’attente et les recettes de six dessertes fictives sur un ou deux PC. |

Chaque ordinateur garde son processeur, sa mémoire et sa carte graphique. Le partage porte sur des calculs indépendants. La cadence d’un jeu déjà ouvert ne dépend pas du nombre de postes reliés à Duo.

## Construire le programme

Cette édition se consulte sous forme de sources. Le dépôt ne contient aucun exécutable. Pour reproduire la construction technique sur Windows x64, l’environnement utilisé comprend PowerShell 7, Node.js 22 ou plus récent, .NET Framework 4.8 avec son compilateur C# et le [runtime Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/).

Depuis la racine du dépôt, dans PowerShell 7 avec un compte standard, lancer les commandes suivantes.

```powershell
pwsh -NoProfile -File .\assembler.ps1
.\dist\Duo\Sillage-Duo.exe
```

Le script récupère le [SDK Microsoft.Web.WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) sur NuGet, vérifie son empreinte et contrôle la signature des trois DLL Microsoft. Les bibliothèques et leurs notices sont placées dans le dossier de construction. Le programme construit localement n’est pas signé par un éditeur Windows.

Un paquet SDK de même empreinte déjà disponible peut être indiqué avec `-PaquetWebView2 chemin\vers\microsoft.web.webview2.1.0.4402.50.nupkg`. Aucune dépendance npm n’est nécessaire.

## Relier les deux postes

1. Ouvrir la même édition de Duo sur les deux ordinateurs d’un réseau privé de confiance.
2. Sur le second, choisir **Partager le calcul**, sélectionner la carte réseau et créer une invitation. Elle expire après quatre minutes.
3. Sur le premier, choisir **Piloter ici**, sélectionner la carte du même réseau et saisir l’adresse IPv4 et les 32 caractères affichés par l’autre ordinateur.
4. Comparer les six chiffres à l’écran et accepter sur le second poste uniquement s’ils correspondent. En cas de doute, annuler.
5. Ouvrir **Simulations** sur le premier PC et choisir **Répartir sur les deux PC**. Le régional se calcule ici et l’express sur le second poste.

Le test peut aussi fonctionner sur un seul ordinateur avec **Lancer les six essais**. Pour le jeu à distance, suivre le [guide Moonlight et Sunshine](https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide). Le jumelage de ces applications est distinct. Elles ne sont ni incluses ni installées par Duo.

## Le train des deux rives

Le modèle de démonstration `moteur.js` relie deux gares distantes de 18 km. La demande du matin et du soir est inversée entre les rives. On compare deux capacités et trois intervalles de départ. Le parc disponible et le retournement des trains limitent la cadence.

| Matériel fictif | Vitesse maximale | Places | Rames disponibles |
| --- | ---: | ---: | ---: |
| Régional | 135 km/h | 420 | 6 |
| Express | 216 km/h | 308 | 5 |

Chaque variante utilise les mêmes douze tirages reproductibles. Une journée met en place le service. Les 72 relevés horaires suivants couvrent trois jours complets. L’attente affichée est celle des voyageurs montés à bord. Le modèle écarte les personnes qui ont attendu plus de trente minutes. Les tarifs et coûts sont illustratifs. Les résultats servent à tester la répartition des calculs.

## Confidentialité

Le programme commence en local. Une invitation ouvre une écoute temporaire sur l’adresse choisie, port TCP 47973. Duo utilise TLS 1.2, une empreinte de certificat de session et une confirmation visuelle. Ne pas exposer ce port sur Internet. Les deux hôtes doivent être sur le même sous-réseau IPv4, ou sur le même réseau Tailscale (adresses 100.64.0.0/10, adaptateur Tailscale uniquement). Les essais automatisés utilisent la boucle locale uniquement.

Après accord, le partage comprend le modèle du PC, le système, le CPU, le GPU et son pilote, les compteurs d’utilisation, la mémoire et l’alimentation. Les messages de calcul ne contiennent que des scénarios prédéfinis et leurs résultats. Le protocole ne propose ni transfert de fichiers ni exécution de commande distante. [Détails et limites](SECURITY.md)

## Vérifications

```powershell
pwsh -NoProfile -File .\assembler.ps1 -Tests
pwsh -NoProfile -File .\tester.ps1 -Epreuve normal
pwsh -NoProfile -File .\tester.ps1 -Epreuve reprise
pwsh -NoProfile -File .\tester.ps1 -Epreuve seul
pwsh -NoProfile -File .\tester.ps1 -Epreuve petit
```

La construction de test contrôle un refus de jumelage, un accord et les échanges de résultats. Chaque essai d’interface recalcule et compare 432 relevés à ceux du modèle autonome. Relancer la construction avec `-Tests` pour ouvrir une nouvelle série. Garder les sorties de test dans `dist` hors du dépôt.

## Droits

© 2026 mathiouseee. Dépôt public de consultation. Aucune licence générale de réutilisation, de modification ou de redistribution n’est accordée. Les usages prévus par les [conditions de GitHub](https://docs.github.com/fr/site-policy/github-terms/github-terms-of-service) et les dispositions applicables restent inchangés. Les produits et bibliothèques tiers conservent leurs propres conditions.
