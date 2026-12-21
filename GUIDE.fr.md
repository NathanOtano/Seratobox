# Seratobox sur Windows x64

Version expérimentale. Utilise une clé de test et termine tout export avant l’essai.
Installe [WinFsp](https://winfsp.dev/rel/) avec le composant .NET sur le PC.
Il faut aussi .NET Framework 4.8 et Serato DJ Pro.

1. Décompresse sur le PC. Lance **Seratobox.exe**, ouvre Serato et branche une
   seule clé amovible FAT, FAT32 ou exFAT avec un export classique rekordbox.
2. Près de l’horloge, ouvre **État**. La première détection de Serato peut prendre
   12 secondes. Le lecteur virtuel utilise une lettre libre. Garde la clé branchée.
3. Dans **Preview** puis **Preview**, compare les titres et les BPM avant tout
   import ou chargement. Trois morceaux maximum sont proposés. Un cadenas peut
   apparaître. Serato peut mémoriser les chemins.
4. Si cet aperçu convient, décharge les platines, choisis **Quitter**, puis lance
   **Full.cmd** pour afficher les listes sous **Seratobox**. Ce mode reste actif
   jusqu’à la fermeture du programme. Une nouvelle exportation peut changer les
   chemins et laisser des doublons dans Serato.
5. Pour retirer la clé, décharge d’abord les morceaux, sélectionne **Déconnecter
   et suspendre**, attends la disparition du disque virtuel et éjecte la clé dans
   Windows. **Reprendre / actualiser** relit le catalogue.

Si plusieurs clés sont reconnues, garde seulement celle voulue et clique sur
**Reprendre / actualiser**. Un export OneLibrary seul ne suffit pas. L’application
ne transforme pas les grilles, boucles ou repères. Vérifie le fonctionnement sur
ta configuration avant une prestation.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
