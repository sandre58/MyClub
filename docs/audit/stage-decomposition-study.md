# Étude de découpage de `Stage` (lot 3 de l'audit)

**Périmètre :** [`src/PlayUp/MyClub.PlayUp.Domain/Stages/Stage/Stage.cs`](../../src/PlayUp/MyClub.PlayUp.Domain/Stages/Stage/Stage.cs), agrégat racine d'une phase de compétition.
**Constat d'origine :** 5 038 lignes, une seule classe `sealed`, environ 180 membres publics ou internes (audit, point P4).
**Statut :** découpage par cluster engagé en premier lot. Les étapes suivantes restent à arbitrer.

---

## 1. Ce que le fichier contient

Le fichier mélange neuf responsabilités. Les noms ci-dessous sont ceux des méthodes publiques ou internes.

| Cluster | Méthodes représentatives | Invariants principaux |
| --- | --- | --- |
| **Cycle de vie** | `Prepare`, `Start`, `Suspend`, `Resume`, `Complete`, `RevertToDraft`, `RevertToReady`, `Rename` | Transitions de `StageStatus`, verrouillage de structure hors brouillon |
| **Règles héritées et matérialisées** | `ReplaceRegulation`, `ReplaceMatchRules`, `ReplaceStandingRules`, `BindToCompetition`, `PropagateBoundDefaults`, `ReplaceDefaultTieFormat`, `EnsureTieFormatMutationAllowed` | Liaison aux règles de compétition, propagation des défauts, `Unbind*` lors d'un changement |
| **Règles de sortie** | `ReplaceQualificationRules*`, `ReplaceProgressionRules*`, `ReplaceFinalRankingRules*` | Mutabilité selon l'état (opérationnel ou non), réapplication après résolution |
| **Pénalités** | `AddPenalty`, `RemovePenalty`, `FindPenalty` | Mutables jusqu'à `Completed` |
| **Tirages** | `ReplaceDrawRules`, `CreateDraw`, `ConfigureDrawInputs`, `RecordDrawResolution`, `MarkDrawNoSolution`, `PublishDraw`, `CancelDraw` | Règles figées une fois un tirage résolu |
| **Groupes et placements manuels** | `AddGroup`, `RemoveGroup`, `RenameGroup`, `AssignEntryToGroup`, `AssignManualEntriesToGroup`, `FindManual*Refusal`, `RemoveEntryFromGroup`, `ArrangeGroups`, `SetPlacesPerGroup` | Capacité des groupes, verrouillage par résolution ou par match attaché |
| **Slots et entrées résolues** | `AddSlot`, `RemoveSlot`, `AssignEntryToSlot`, `ApplyResolvedEntry*`, `ClearResolvedEntry`, `Write*ResolutionProvenance`, `AddResolvedPopulationEntry`, `RecordFormPathResolution` | Provenance de chaque résolution, unicité des emplacements |
| **Tableau de coupe (cup tree)** | `ReplaceBracketPairs`, `MaterializeCupTree`, `ReplaceCupTreeShape`, `AppendCanonicalBracketPairs`, `ClearInboundProgressionSlotTargets` | Forme du tableau, cohérence des paires et des tours |
| **Système suisse** | `SetSwissSettings`, `RecordSwissBye`, `AddSwissRoundMatchday`, `AddSwissRoundFixture`, `AttachSwissRoundMatch`, `RemoveSwissRoundMaterialization` | Réservé aux compositions suisses (`EnsureNotSwiss`) |
| **Tours, journées, rencontres** | `AddRound*`, `RemoveRound`, `AddMatchday*`, `AddFixture*`, `AttachMatch*`, `DetachMatch*`, `ApplyMatchPlacements`, `ReplaceFixtureSlots` | Numérotation, présence de rencontres attachées, mode production de matchs |

Le fichier contient aussi environ 40 méthodes `Ensure*` et plusieurs `Find*Refusal`. Elles sont partagées entre plusieurs clusters : ce sont des gardes, pas une responsabilité propre.

---

## 2. Stratégie retenue : découpage par `partial` avant toute extraction

Trois options étaient envisageables :

1. **Extraire des classes séparées** (par exemple `StageDrawBook`) qui détiennent leur propre état. C'est la cible à terme, mais elle impose de déplacer les champs (`_draws`, `_groups`, `_rounds`, etc.) et les invariants qui les lient. Risque élevé.
2. **Découper la classe en fichiers `partial`**, un fichier par cluster. Le comportement et l'API ne changent pas. Risque quasi nul, revue simple.
3. **Ne rien faire** et conserver un fichier de 5 000 lignes.

**Choix : option 2 d'abord.** Elle rend le fichier navigable et délimite les clusters sans toucher au modèle. Elle prépare l'option 1, car une fois les clusters isolés on voit précisément quels champs chaque cluster lit et écrit.

### Premier lot livré : tirages

- `Stage.Draws.cs` contient `ReplaceDrawRules`, `HasDrawWithGeneratedResolution` et les sept méthodes de cycle de vie des tirages (`CreateDraw` jusqu'à `CancelDraw`).
- `Stage.cs` ne contient plus ces membres ; la classe devient `public sealed partial class Stage`.
- Aucun changement de signature, d'accessibilité ou de logique.
- Vérification : build `MyClub.PlayUp.Domain.Tests` et `MyClub.PlayUp.Application.Tests` sans avertissement ; 1 095 tests Domain et 2 318 tests Application réussis.

---

## 3. Étapes suivantes (à arbitrer, une PR par étape)

1. **Découpage par cluster** pour les clusters restants (règles de sortie, pénalités, groupes, slots, cup tree, suisse, tours et rencontres). Chaque cluster est un fichier `Stage.<Cluster>.cs`. Même garde-fou : build, tests Domain et Application.
2. **Extraction des gardes** : les méthodes `Ensure*` et `Find*Refusal` qui ne lisent qu'un sous-ensemble de champs peuvent devenir des fonctions statiques sur des données explicites, sans changer les messages d'erreur. Les tests existants vérifient les codes et messages.
3. **Extraction d'objets d'état** seulement pour les clusters dont les champs sont disjoints des autres. Candidat probable : les tirages, déjà isolés au lot 3. Ne pas extraire un cluster qui partage des invariants avec le cycle de vie sans test de caractérisation préalable.

## 4. Points de vigilance

- Les tests `Stages` du domaine (43 fichiers) et de l'application (102 fichiers) sont le filet principal. Ils ne couvrent pas toutes les combinaisons de transitions. Avant l'étape 3, ajouter des tests de caractérisation sur les transitions du cycle de vie.
- `Stage.cs` est référencé par la persistance (`Infrastructure/Persistence/Configurations`). Un découpage `partial` ne change pas le mapping EF, mais toute extraction de champ l'impacte. Vérifier la configuration avant chaque étape 3.
- Le registre de dettes (AUD-0010, `UseCaseExecutor.Stages`) reste distinct. Le découpage de `Stage` n'en règle pas la taille.

---

## 5. Suivi des extractions

| Cluster | Fichier | Statut |
| --- | --- | --- |
| Tirages | `Stage.Draws.cs` | Extrait |
| Pénalités | `Stage.Penalties.cs` | Extrait (`AddPenalty`, `RemovePenalty`, `FindPenalty`, `EnsurePenaltiesMutable`) |
| Système suisse | `Stage.Swiss.cs` | Extrait (commandes publiques et gardes privées associées) |
| Règles de sortie | `Stage.ExitRules.cs` | Extrait (qualification, progression, placement : Replace* publics et Apply*Replacement) |
| Tours et journées | `Stage.Rounds.cs` | Extrait |
| Tours, journées, rencontres et placements de rencontres | `Stage.Fixtures.cs` | Extrait |
| Groupes et placements manuels | `Stage.Groups.cs` | Extrait (commandes, refus manuels, gardes associées) |
| Cup tree et tableaux de paires | `Stage.CupTree.cs` | Extrait |
| Slots, résolutions, composition, affectation | `Stage.Resolution.cs` | Extrait |
| Création, cycle de vie, règles héritées et liaison à la compétition, requêtes | `Stage.cs` | Reste dans le fichier principal (noyau de l agrégat) ; découpage possible dans une étape ultérieure |
