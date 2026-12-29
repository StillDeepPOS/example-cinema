# Cinéma simple

> [English version](README.md) · [README principal en français](../README.fr.md)

Le plus petit exemple lisible des programmes d'un cinéma, en WinForms ordinaire (contrôles standard, sans style, sans
composant externe) et, pour le site, en deux petites pages. L'intérêt n'est pas dans les écrans : il est dans **la façon dont un
écran parle à StillDeep**. Les programmes complets de ce dépôt sont dans `Cinema/`.

## Où regarder

| Projet | Contenu |
|---|---|
| `Lib/Core` (`SimpleCinema.Core`) | **Tous les appels à StillDeep, et rien d'autre.** Aucune fenêtre, aucune référence à WinForms. Commencez ici. |
| `Lib/Forms` (`SimpleCinema.Forms`) | Les fenêtres communes aux postes : connexion, ouverture et fermeture du quart, séances et sièges, catalogue, panier, paiement, recherche de client, questions des extensions. Affichage seulement : elles appellent `SimpleCinema.Core`, jamais le contrat. |
| `BoxOffice` | Les films et leurs séances, les sièges, les billets de chaque tarif ; le panier et son paiement à côté |
| `Concession` | Les articles du casse-croûte, et les billets dans un second onglet : un seul panier, un seul paiement |
| `Kiosk` | Une fenêtre sans employé : séance, sièges, carte |
| `Usher` | Le code d'un billet est lu à la porte ; le moteur dit s'il est bon |
| `Website` | Séances, puis sièges et paiement : deux pages rendues au serveur, sans script ni base |

### `SimpleCinema.Core`, un fichier par sujet

| Fichier | Appels du contrat |
|---|---|
| `StillDeepPost.cs` | Démarre le poste dans ce processus (`StillDeep.Pos.Lib`), ouvre le contrat sur son lien direct, suit la session. |
| `Employees.cs` | `UserService.ListUsersForPost`, `SessionService.SignIn` / `SignOut` |
| `ShiftDesk.cs` | `ShiftService.OpenShift`, `PrepareCloseShift`, `CloseShift`, `PauseShift`, `ResumeShift` |
| `Catalog.cs` | `CatalogService.ListCategories`, `SearchProducts` |
| `Sale.cs` | `SalesService.CreateCart`, `AddItem`, `UpdateQuantity`, `RemoveLine`, `AssociateMember`, `CancelSale`, `BeginPayment`, `SelectPaymentMethod`, `ProcessPayment`, `FinalizeTransaction`, `HistoryRecoveryService.GetDocumentOutcome`, `AgeVerificationService.ConfirmAge`, `ReceiptService.EmitReceipt`, `PrintingService.GetSalePrints`, et les questions des extensions |
| `Customers.cs` | `MemberService.SearchMembers` |
| `Shows.cs` | `SchedulingService.ListEvents`, `GetSchedules`, `GetSeatMap`, `SalesService.AddTickets` |
| `Door.cs` | `StayAdmissionService.CheckTicket` |
| `OnlineTickets.cs` | Un panier par visiteur : `SalesService.CreateCart`, `AddTickets`, `BeginPayment`, `ProcessPayment`, `FinalizeTransaction`, `CancelSale`, puis les billets en PDF (`ReceiptService.EmitReceipt`) |

## Règles que suit cet exemple

- **Le moteur décide, l'écran montre.** Prix, taxes, totaux, monnaie à rendre, droits, sièges libres, durée de vente
  d'une séance commencée, billet accepté à la porte : tout vient de StillDeep. Un refus revient en `RpcException` ; `StillDeepPost.Explain` en
  donne le texte dans la langue de l'écran, et la fenêtre le montre.
- **Chaque fenêtre dit qui peut l'ouvrir.** Chaque vue et chaque boîte déclare sa règle (`[RequiresPermission]`,
  `[SignedInPage]`, `[PublicPage]`), jugée par `Employees.CanView` sur les droits de la session : un onglet auquel l'employé n'a
  pas accès n'est pas construit, et l'écran de travail disparaît à la déconnexion.
- **Un paiement n'est jamais pris deux fois.** Après une réponse perdue, la même demande repart avec la même
  `idempotency_key` : la caisse rend sa première réponse.
- **Un panier par poste.** Des billets et du maïs soufflé vont dans la même vente et se paient ensemble. Les sièges sont tenus dès
  qu'ils sont au panier, et rendus quand la vente est annulée.
- **Une extension ou un article peut poser une question avant d'accepter** (l'âge de l'acheteur, par exemple). `Sale` pose la
  question et refait le même geste avec la réponse.
- **L'argent est en cents entiers** (`Money.Cents`), les quantités en millièmes d'unité (`Quantity.MilliUnits`). Jamais de
  virgule flottante.
- **StillDeep ne compte personne dans la salle** : la porte dit si un billet est bon, pas combien de gens sont entrés. Rien n'est
  imité.

## Lancer

Un simple clone tourne sur le serveur de démonstration hébergé : la compilation restaure les paquets StillDeep du dossier
`Core/` de la racine, et chaque programme se connecte avec l'identité de démonstration scellée.

```bat
dotnet run --project Example\BoxOffice
dotnet run --project Example\Concession
dotnet run --project Example\Kiosk
dotnet run --project Example\Usher
```

Les postes sont Windows seulement. Le site tourne sur tout système et répond sur <http://localhost:5290> :

```bash
dotnet run --project Example/Website
```

Le `pos.json` à côté de chaque exécutable porte `demo_mode: true` et la sorte de poste qu'il joue (`demo_post`) ; l'adresse
du serveur n'y est pas, elle est dans `demo-identity.enc`, le même fichier que les programmes complets (voir « Communiquer
avec le serveur » du [README](../README.fr.md#communiquer-avec-le-serveur) principal). Sur une même machine, un programme
simple est le même poste que sa version complète, et un poste tourne dans un seul programme à la fois : fermez d'abord la
version complète. `--lang en` affiche les écrans en anglais. Employés de démonstration :
`billet1`, `comptoir1`, `placier1` ; mot de passe `stilldeep123` ; personne ne se connecte sur le site ni sur la borne.
