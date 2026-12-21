# Seratobox sur Windows x64

Version expérimentale. Utilise une clé de test et termine tout export avant l’essai.
Installe [WinFsp](https://winfsp.dev/rel/) avec le composant .NET sur le PC.
Il faut aussi .NET Framework 4.8 et Serato DJ Pro.

1. Décompresse sur le PC. Lance **Seratobox.exe**, ouvre Serato et branche une ou
   plusieurs clés amovibles FAT, FAT32 ou exFAT avec un export classique rekordbox.
2. Près de l’horloge, ouvre **État**. La première détection de Serato peut prendre
   12 secondes. Chaque clé obtient une lettre virtuelle libre.
3. Dans **Preview** puis **Preview**, compare les titres et les BPM avant tout
   import ou chargement. Trois morceaux maximum par clé sont proposés. Un cadenas peut
   apparaître. Serato peut mémoriser les chemins.
4. Si cet aperçu convient, décharge les platines, choisis **Quitter**, puis lance
   **Full.cmd** pour afficher les listes sous **Seratobox**. Ce mode reste actif
   jusqu’à la fermeture du programme. Une nouvelle exportation peut changer les
   chemins et laisser des doublons dans Serato.
5. Pour retirer une clé, décharge ses pistes. Dans **Déconnecter une clé**,
   choisis la lettre de la clé physique. Attends que son volume virtuel disparaisse,
   puis éjecte la clé dans Windows. Les autres restent montées.
6. **Reprendre** reconnecte les clés suspendues. **Suspendre toutes les clés**
   coupe tous les volumes virtuels. Décharge toutes les pistes au préalable.

La lettre source, le nom de la clé et un suffixe identifient chaque dossier.
En cas de problème, consulte **État**. Chaque clé nécessite une lettre libre.
Un export OneLibrary seul ne suffit pas. L’application
ne transforme pas les grilles, boucles ou repères. Vérifie le fonctionnement sur
ta configuration avant une prestation.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
