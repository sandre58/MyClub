# Audit technique — suivi des lots

Suivi du plan d'amélioration issu de l'audit technique (lecture seule, puis lots successifs). Chaque ligne renvoie au lot et à la branche ou au commit qui le porte.

| Lot | Contenu | Statut |
| --- | --- | --- |
| 1 | P2 routes de prototypage hors production ; P12 tests Docker non silencieux ; P16 actions CI épinglées par SHA | Mergé (PR #275) |
| 2 | P3 catch-all dans `Application/Reads` restreints aux exceptions métier, test d'architecture associé | Branche `fix/audit-lot2-read-catches` |
| 3 | P4 découpage de `Stage` en fichiers `partial` par cluster (`Stage.Draws`, `Penalties`, `Swiss`, `ExitRules`, `Rounds`, `Fixtures`, `Groups`, `CupTree`, `Resolution`) ; `Stage.cs` passe de 5 038 à 1 855 lignes | Branche `fix/audit-lot3-stage-decomposition` |
| 4 | P5 découpage de `UseCaseExecutor.Stages` ; P9 découpage de `StageEndpoints` ; voir détail ci-dessous | Branche `fix/audit-lot4-hygiene` |

## Lot 4 — détail

| Point | Traitement | Raison |
| --- | --- | --- |
| P5 `UseCaseExecutor.Stages` (2 143 lignes) | Découpé en `UseCaseExecutor.Draws.cs`, `.Rules.cs`, `.ResolutionRelease.cs` (partial, déplacement verbatim) ; le fichier d'origine passe à 1 146 lignes | Mécanique, sans changement de signature |
| P9 `StageEndpoints` (méthode `MapStageEndpoints` de 1 140 lignes) | La méthode appelle désormais cinq méthodes privées par domaine fonctionnel (structure, règles, lecture et cycle de vie, résolution, tirages et planning) ; les 61 routes sont inchangées | Même routage, même ordre d'enregistrement |
| P14 clé de verrou `CompetitionAdvisoryLock.Key` (XOR des deux moitiés du GUID) | **Non traité.** Une collision ne fait que sérialiser deux écritures indépendantes, sans effet sur la cohérence. Changer la clé touche le code de production et une dizaine de tests qui calculent la même clé avec `pg_advisory_lock(@key)`. | Coût de changement disproportionné au risque |
| P7 `System.Text.Json` dans `ProgressionDestination` et `QualificationDestination` (attributs `[JsonConstructor]`) | **Reporté.** `ProgressionPathJsonConverter` (Infrastructure) désérialise ces types directement. Retirer l'attribut casserait la lecture des données persistées. La correction demande un DTO de persistance dans Infrastructure et une migration de format, à arbitrer. | Risque sur les données existantes |
| P8 contrats HTTP important des namespaces Domain | **Reporté.** Les `using` identifiés concernent surtout des enums et value objects utilisés comme types de requête. Pas de fuite de types d'agrégat constatée dans cet échantillon. À confirmer par une revue ciblée. | Pas de défaut avéré |
| P15 documentation d'audit volumineuse (`docs/audit/`) | **Reporté.** Déplacer ou archiver les plans de phase casse des liens référencés depuis Notion et d'autres docs. Décision de rangement à prendre avec le propriétaire du dépôt. | Décision organisationnelle |

## Lot 5 (non engagé)

- Authentification et TLS de l'API Host (P1, AUD-0008, trajectoire C). Décision produit.
- Jetons de concurrence optimiste (`xmin` ou `rowversion`) sur les agrégats, avant toute parallélisation des écritures.
