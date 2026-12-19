# Sécurité et limites de Sillage Duo

L’édition 0.2.0 est expérimentale. Utiliser uniquement des postes connus sur un réseau privé de confiance. Les contrôles automatisés vérifient le fonctionnement de deux instances locales. Ils ne constituent pas un audit de sécurité.

## Données et connexion

- L’application lit les compteurs locaux de Windows. Elle n’ouvre pas d’écoute au démarrage.
- L’invitation utilise une adresse IPv4 sélectionnée par l’utilisateur, sur le port TCP 47973. Ne pas créer de redirection de port sur la box. Annuler la demande si les six chiffres ne concordent pas sur les deux écrans.
- Un seul pair est admis. Le client vérifie l’empreinte saisie. L’autre poste doit accepter explicitement. Les invitations expirent après quatre minutes, la confirmation après 90 secondes.
- Chaque poste exécute la copie locale du même exemple ferroviaire. Le canal borne les messages à 16 384 octets. Les variantes, le nombre de points et l’ordre des réponses sont contrôlés. Les valeurs d’un autre ordinateur restent déclaratives.
- Les données partagées incluent le type de machine, les composants, la version du système et du pilote, les compteurs de charge et mémoire, l’alimentation, les temps de réponse et les résultats. Les identifiants de processus utilisés localement par les compteurs ne sont pas transmis.
- La fermeture coupe la connexion. Le profil de rendu de WebView2 se trouve dans le dossier local de l’utilisateur, sous SillageDuo/Public02. Le dossier de développement dist peut contenir des captures, des journaux, des informations matérielles et des invitations de test expirées. Il est exclu de Git.
- Le lecteur de jeu à distance et le serveur de diffusion sont des logiciels externes. Leurs propres réglages et leurs propres mécanismes de jumelage s’appliquent.

## Signaler un problème

Pour une anomalie d’affichage, indiquer la version, les actions nécessaires et le résultat attendu. Masquer les adresses, codes et noms de machine avant de joindre une image. Pour un problème sensible, contacter le propriétaire en privé. Ne jamais déposer d’identifiants, de journaux complets, de certificats ou d’invitations dans une issue publique.
