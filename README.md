# BRASA · Kebab Restaurant VR — Sistemes de Locomoció i Sistemes d'Interacció amb Objectes en Realitat Virtual

Projecte de realitat virtual desenvolupat amb **Unity 6.3 LTS (`6000.3.24f1`)**, **Universal Render Pipeline (URP)**, **OpenXR (`1.19.0`)** i **XR Interaction Toolkit (`3.3.2`)** per a visors **Meta Quest 3 / Quest 3S**.

---

## 1. Dades del projecte i autoria

- **Títol del projecte:** BRASA — Kebab Restaurant VR & Laboratori de Locomoció i Interacció VR
- **Autors:** Arnau Esquís i Zoran (`Arnau i Zoran`)
- **Versió de Unity:** `6000.3.24f1` (Unity 6.3 LTS)
- **Paquets XR principals:**
  - `com.unity.xr.interaction.toolkit`: `3.3.2`
  - `com.unity.xr.openxr`: `1.19.0`
  - `com.unity.xr.core-utils`: `2.5.3`
  - `com.unity.inputsystem`: `1.20.0`
- **Escenes del projecte:**
  1. **[`Assets/Kebab/Scenes/Restaurant.unity`](Assets/Kebab/Scenes/Restaurant.unity) (Joc principal — Restaurant BRASA):** Utilitza **exclusivament el sistema oficial de teletransportació d'XR Interaction Toolkit** (`TeleportationProvider`, `TeleportationArea`, `TeleportationAnchor` i `XRRayInteractor`), **sense moviment continu, sense gir artificial (`Snap`/`Continuous Turn`) i sense vinyeta**, combinat amb interacció directa d'objectes (`XRDirectInteractor` + `XRGrabInteractable`) per agafar ingredients, salses, pa pita i els models 3D de carn tallada de pollastre (*pollo*) i vedella (*carne*).
  2. **[`Assets/Kebab/Scenes/Testing.unity`](Assets/Kebab/Scenes/Testing.unity) (Escena d'experimentació — Activitats pràctiques de Sistemes de Locomoció i Sistemes d'Interacció amb Objectes):** Escena clonada i ampliada (16 × 16 m) que reuneix tots els sistemes de locomoció i les **5 estacions d'interacció amb objectes VR** (3 cubs amb diferents modalitats de *Grab* i `Movement Type`, botó virtual `XRSimpleInteractable` amb llum, interfície `World Space` amb `XRPokeInteractor`, sistema d'encaix `XRSocketInteractor` i 4 ampliacions opcionals).

![Vista general completa de l'escena Testing.unity amb Locomoció i Laboratori d'Interacció](Documentation/Sprint2_Evidencies/01_Escena_Completa_Locomocio.png)

---

## PART I · Activitat Pràctica: Sistemes d'Interacció amb Objectes en Realitat Virtual

A la zona Sud i Sud-Est de [`Testing.unity`](Assets/Kebab/Scenes/Testing.unity) (`06 · Laboratori Sistemes d'Interaccio amb Objectes VR`) s'han construït i organitzat **5 estacions d'interacció independents** perquè es puguin provar individualment amb les Meta Quest 3S.

### 1. Resum dels sistemes d'interacció, components i propietats principals

| Estació / Interacció | Components principals necessaris | Propietats clau i `Interaction Layer Mask` |
| :--- | :--- | :--- |
| **2.1. Cub 01 · Interacció Directa** | `XRGrabInteractable` + `Rigidbody` + `BoxCollider` ↔ `XRDirectInteractor` + `SphereCollider (isTrigger)` | • `InteractionLayers = Default` (`1 << 0`)<br/>• `MovementType = Instantaneous`<br/>• `UseDynamicAttach = true` |
| **2.2. Cub 02 · Interacció per Raig** | `XRGrabInteractable` + `Rigidbody` + `BoxCollider` ↔ `XRRayInteractor` (`StraightLine`) + `XRInteractorLineVisual` | • `InteractionLayers = RayGrab` (`1 << 2`)<br/>• `MovementType = Kinematic`<br/>• `UseForceGrab = true`, `MaxRaycastDistance = 8 m` |
| **2.3. Cub 03 · Visual i Llançament** | `XRGrabInteractable` + `Rigidbody (ContinuousDynamic)` + `BoxCollider` + [`VisualThrowCubeFeedback.cs`](Assets/Kebab/Scripts/VisualThrowCubeFeedback.cs) | • `InteractionLayers = Default \| RayGrab`<br/>• `MovementType = VelocityTracking`<br/>• `ThrowOnDetach = true`, `ThrowVelocityScale = 1,45`<br/>• Esdeveniments `hoverEntered/Exited`, `selectEntered/Exited`, `activated` |
| **3. Botó Virtual + Llum d'Escena** | `XRSimpleInteractable` + `BoxCollider` + [`VirtualLightToggleButton.cs`](Assets/Kebab/Scripts/VirtualLightToggleButton.cs) + `Light (Point)` | • `InteractionLayers = Default \| RayGrab`<br/>• `SelectMode = Single`<br/>• Vinculació d'esdeveniments `hoverEntered`, `selectEntered` i `activated` per encendre/apagar el llum |
| **4. Interfície UI `World Space` (Prémer amb el dit / Poke)** | `Canvas (WorldSpace)` + `TrackedDeviceGraphicRaycaster` + `EventSystem` + `XRUIInputModule` + `UI.Button` + `BoxCollider` ↔ `XRPokeInteractor` | • `RenderMode = WorldSpace` (`scale = 0,001`)<br/>• `XRPokeInteractor`: `PokeDepth = 0,08 m`, `PokeSelectWidth = 0,025 m`, `EnableUIInteraction = true`<br/>• Activa [`WorldSpacePokeUIController.cs`](Assets/Kebab/Scripts/WorldSpacePokeUIController.cs) sense usar el raig |
| **5. Encaixar Peça en Receptacle** | **Peça:** `XRGrabInteractable` + `Rigidbody` + `BoxCollider`<br/>**Receptacle:** `XRSocketInteractor` + `SphereCollider (isTrigger)` + `SocketAttachTransform` | • **Receptacle:** `InteractionLayers = SocketPiece` (`1 << 3`), `AttachTransform = SocketAttachTransform`, `ShowInteractableHoverMeshes = true`<br/>• **Peça:** `InteractionLayers = Default \| SocketPiece` |
| **6. Ampliacions Opcionals (x4)** | 1. **Dues mans:** `XRGrabInteractable (Multiple)` + `XRGeneralGrabTransformer`<br/>2. **Palanca 1 eix:** `HingeJoint` + `XRGrabInteractable`<br/>3. **Escalada:** 4 `ClimbInteractable` + `ClimbProvider`<br/>4. **UI amb Raig + Esdeveniments:** `XRRayInteractor (enableUIInteraction)` | • `SelectMode = Multiple`, `AllowTwoHandedScaling = true` (`0,5x..2,2x`)<br/>• `HingeJoint`: `axis = (1, 0, 0)`, `limits = [-45°, +45°]`<br/>• `ClimbProvider` vinculat al `LocomotionMediator` |

---

### 2. Agafar i manipular objectes: Els 3 Cubs (`XRGrabInteractable`) i comparativa de `Movement Type`

A l'**Estació 01** s'han disposat tres cubs amb `XRGrabInteractable`, `Rigidbody` i `BoxCollider`, configurats cadascun amb una modalitat d'interacció i un `Movement Type` diferent:

1. **Primer cub (`Cub 01 · Interaccio Directa` — Daurat):**
   - Configurat a la capa `Default` (`1 << 0`), que és la mateixa que tenen els **`XRDirectInteractor`** de les mans VR (i exclòs de la capa `RayGrab`), de manera que l'usuari només el pot agafar quan s'hi apropa físicament i el toca amb la mà virtual.
   - Utilitza `MovementType = Instantaneous`.
2. **Segon cub (`Cub 02 · Interaccio per Raig` — Blau sobre pedestal):**
   - Configurat exclusivament a la capa `RayGrab` (`1 << 2`), compatible amb el **`Distance Grab Ray Interactor` (`XRRayInteractor`)**. Això permet seleccionar-lo i atraure'l a distància apuntant-hi amb el raig recte sense tocar-lo directament.
   - Utilitza `MovementType = Kinematic`.
3. **Tercer cub (`Cub 03 · Visual i Llancament` — Vermell → Daurat/Verd/Cian):**
   - Incorpora el component [`VisualThrowCubeFeedback.cs`](Assets/Kebab/Scripts/VisualThrowCubeFeedback.cs) que escolta els esdeveniments d'XRI: canvia a **daurat** en fer *Hover*, a **verd brillant** en *Seleccionar/Agafar* (`selectEntered`) i a **cian** en *Activar* (`activated`).
   - Configurat amb `MovementType = VelocityTracking`, `throwOnDetach = true` (`throwVelocityScale = 1,45`) i `CollisionDetectionMode.ContinuousDynamic`. Quan es deixa anar en moviment, surt projectat i **tomba físicament les 3 bitlles (`Bitlla Fisica 01..03`)** situades sobre la taula de destí.

| 3 Cubs: Directe, Raig a distància i Canvi Visual en Agafar | Llançament físic del Cub 3 impactant contra les bitlles |
| :---: | :---: |
| ![Prova dels 3 Cubs: Direct, Ray i Visual](Documentation/Sprint2_Evidencies/09_Tres_Cubs_Direct_Ray_VisualThrow.png) | ![Llançament físic del Cub 3 tombant les bitlles](Documentation/Sprint2_Evidencies/03_Drop.png) |

#### Comparativa de `XRDirectInteractor` vs. `XRRayInteractor` i dels 3 `Movement Type`

- **Diferència entre `XRDirectInteractor` i `XRRayInteractor`:**
  - L'**`XRDirectInteractor`** utilitza un volum de col·lisió proper (`SphereCollider` amb `isTrigger = true` de radi `0,13 m` a la mà) per detectar objectes dins de l'abast natural del braç, oferint una manipulació molt orgànica i precisa per a objectes propers (com el Cub 1 o els ingredients del kebab).
  - L'**`XRRayInteractor`** projecta un `Raycast` a distància (`maxRaycastDistance = 8 m`), permetent seleccionar objectes llunyans o fora de l'abast físic (com el Cub 2 sobre el pedestal) i portar-los a la mà (`useForceGrab = true`). Separar les **`InteractionLayerMask`** (`Default` vs. `RayGrab`) evita agafar accidentalment objectes amb el raig quan només volem agafar un objecte proper amb la mà.

| `Movement Type` (`XRGrabInteractable`) | Comportament en agafar i moure | Comportament en xocar amb altres objectes / parets | Quan utilitzar-lo |
| :--- | :--- | :--- | :--- |
| **`Instantaneous`** *(Cub 1)* | Segueix la posició i rotació del controlador cada *frame* amb **latència zero** (1:1 amb la mà). | Ignora les forces del motor físic mentre s'agafa i pot travessar altres colliders estàtics si s'empeny contra una paret. | Objectes lleugers o eines que no han de xocar amb l'entorn mentre es tenen a la mà. |
| **`Kinematic`** *(Cub 2)* | Mou el `Rigidbody` cinemàticament durant el pas de `FixedUpdate` (`Rigidbody.MovePosition`). | Empenta altres `Rigidbody` dinàmics amb força infinita, però continua podent penetrar colliders estàtics. | Objectes agafats a distància per raig o elements que han d'empènyer peces mòbils de manera suau. |
| **`VelocityTracking`** *(Cub 3)* | Mou l'objecte aplicant velocitats lineals i angulars reals al `Rigidbody`. | **Respecta totes les col·lisions físiques:** no travessa taules ni parets, xoca amb altres cossos i conserva la inèrcia en deixar-lo anar (`throwOnDetach`). | **Imprescindible per a llançaments físics** (Cub 3 tombant les bitlles) i manipulació realista en taules de cuina. |

---

### 3. Seleccionar i activar objectes (`XRSimpleInteractable`), Contacte (`XRPokeInteractor`) i Encaix (`XRSocketInteractor`)

A les **Estacions 02, 03 i 04** (alineades a la part frontal de l'escena per provar-les consecutivament) s'han implementat els tres sistemes següents:

![Estacions 02, 03 i 04: Botó Virtual XRSimpleInteractable amb llum encès, Canvas World Space premut amb XRPokeInteractor i Peça encaixada a l'XRSocketInteractor](Documentation/Sprint2_Evidencies/10_SimpleButton_PokeUI_SocketInteractor.png)

1. **Estació 02 · Seleccionar i activar un botó virtual (`XRSimpleInteractable`):**
   - El `Boto Virtual · XRSimpleInteractable` utilitza `XRSimpleInteractable` (que rep esdeveniments d'interacció sense moure ni agafar l'objecte de la seva base) connectat a [`VirtualLightToggleButton.cs`](Assets/Kebab/Scripts/VirtualLightToggleButton.cs).
   - **Diferència entre Seleccionar (`Select`) i Activar (`Activate`):**
     - **Hover (`hoverEntered` / `hoverExited`):** Quan la mà o el raig s'apropa al botó sense prémer cap botó; el capçal canvia a color mostassa per indicar que està a punt.
     - **Seleccionar (`selectEntered` — botó *Grip* o contacte):** Selecciona el botó, enfonsa físicament el capçal `-1,6 cm` i commuta l'estat del **`Llum Escena · PointLight`** i de la bombeta emissiva superior.
     - **Activar (`activated` — gallet *Trigger* mentre s'apunta o es selecciona):** Dispara l'acció secundària d'activació configurada a l'interactor, commutant igualment el llum de l'escena.
2. **Estació 03 · Interacció mitjançant contacte: Prémer amb el dit (`XRPokeInteractor` + Canvas `World Space`):**
   - S'ha creat un **`Canvas` configurat en `RenderMode.WorldSpace`** (`scale = 0,001`, `700 × 480 px`) amb el component **`TrackedDeviceGraphicRaycaster`** i un **`EventSystem`** a l'escena equipat amb **`XRUIInputModule`**.
   - A la punta frontal de cada comandament s'ha afegit un **`XRPokeInteractor`** (`pokeDepth = 0,08 m`, `pokeSelectWidth = 0,025 m`, `enableUIInteraction = true`).
   - Quan l'usuari apropa el dit o la punta del controlador i toca físicament el botó `PREMER AMB EL DIT (POKE)` (sense necessitat d'utilitzar el raig), s'executa [`WorldSpacePokeUIController.cs`](Assets/Kebab/Scripts/WorldSpacePokeUIController.cs): el **Tòtem 3D** del costat canvia de color (daurat → cian → verd → vermell → blau), s'encén un llum d'accent i la pantalla actualitza el comptador de pulsacions.
3. **Estació 04 · Encaixar una peça en un receptacle (`XRGrabInteractable` + `XRSocketInteractor`):**
   - S'ha creat la **`Peca Encaix · XRGrabInteractable`** (cilindre cian amb anell superior, `Rigidbody` i `BoxCollider`) i el **`Receptacle · XRSocketInteractor`** amb un `SphereCollider (isTrigger = true, radius = 0,14 m)`.
   - S'ha configurat una màscara d'interacció dedicada **`SocketPiece` (`1 << 3`)**: el receptacle només accepta objectes de la capa `SocketPiece`, mentre que la peça té les capes `Default | SocketPiece` perquè es pugui agafar amb la mà (`Default`) i encaixar al socket (`SocketPiece`).
   - El receptacle té un fill **`SocketAttachTransform`** a `(0, 0,095, 0)` que defineix la posició i l'orientació vertical exactes que adopta la peça quan s'hi encaixa.

---

### 4. Ampliacions opcionals implementades (Apartat 6)

S'han implementat **quatre de les ampliacions opcionals** proposades a l'enunciat:

![Ampliacions opcionals: Manipulació amb dues mans (Girar i Escalar amb SelectMode Multiple + XRGeneralGrabTransformer) i Palanca restringida a 1 eix (HingeJoint)](Documentation/Sprint2_Evidencies/11_Opcionals_DuesMans_Palanca_Escalada.png)

1. **Manipulació amb dues mans (Girar i Escalar amb dos controladors simultàniament):**
   - Objecte `Objecte Dues Mans · Girar i Escalar` a l'**Estació 05**, configurat amb `XRGrabInteractable` en mode **`selectMode = InteractableSelectMode.Multiple`** i el component **`XRGeneralGrabTransformer`** amb `allowTwoHandedScaling = true`, `clampScaling = true` (`minimumScaleRatio = 0,5`, `maximumScaleRatio = 2,2`) i `allowTwoHandedRotation = FirstHandDirectedTowardsSecondHand`. Quan s'agafen les dues nanses vermelles amb LeftHand i RightHand alhora, separar o ajuntar les mans escala l'objecte en temps real i moure-les el fa girar en l'espai.
2. **Manipulació restringida (Palanca sobre un únic eix):**
   - `Palanca Restringida 1 Eix · HingeJoint` a l'**Estació 05**, combinant `XRGrabInteractable` (`trackRotation = false`, `MovementType = VelocityTracking`) amb un **`HingeJoint`** ancorat a la base sobre l'eix `X` (`axis = (1, 0, 0)`) i límits angulars de **`-45°` a `+45°`**, impedint qualsevol desplaçament o gir fora del seu pla de basculació.
3. **Interacció per escalada (`ClimbInteractable` + `ClimbProvider`):**
   - Escala vertical amb 4 esglaons (`Esglao Escalada 01..04 · ClimbInteractable`) adossada al lateral dret de la `Plataforma 03 · Alta Mirador (1,80 m)`, vinculada al **`ClimbProvider`** de l'`XR Origin` per permetre enfilar-se agafant els esglaons alternadament amb les mans.
4. **Interacció amb interfícies `World Space` mitjançant raig + Diferenciació d'esdeveniments `Hover` / `Select` / `Activate`:**
   - El `Distance Grab Ray Interactor` té activat `enableUIInteraction = true` amb `uiPressInput` vinculat al gallet per poder prémer també el Canvas `World Space` a distància, i el botó virtual diferencia visualment els tres estats d'esdeveniment (`Hover`, `Select` i `Activate`).

---

## PART II · Activitat Pràctica: Sistemes de Locomoció en Realitat Virtual

### 1. Elements arquitectònics i físics de locomoció a `Testing.unity`

1. **3 Plataformes a diferents altures (`0,60 m`, `1,20 m` i `1,80 m`) i 3 Rampes d'accés** transitables amb `CharacterController` + `GravityProvider`.
2. **Circuit d'obstacles** (murs de slalom A i B, barrera baixa de `0,50 m` i pilar de bloqueig de raycast).
3. **Porta física amb `HingeJoint`** (`axis = (0, 1, 0)`, límits `-95°` a `+95°` i ressort d'amortiment).
4. **Trampolí / plataforma elàstica** ([`ElasticTrampolinePlatform.cs`](Assets/Kebab/Scripts/ElasticTrampolinePlatform.cs)) que s'activa al contacte amb el jugador i l'impulsa fins a la Plataforma Alta (`1,80 m`).

| Moviment continu per rampa + `Tunneling Vignette` | Plataformes, rampes i gir `SnapTurn` vs `ContinuousTurn` |
| :---: | :---: |
| ![Continuous Move + Tunneling Vignette](Documentation/Sprint2_Evidencies/02_ContinuousMove_Rampa_Vinyeta.png) | ![Plataformes i Sistemes de Gir](Documentation/Sprint2_Evidencies/03_SnapTurn_vs_ContinuousTurn.png) |

| `TeleportationArea` i `TeleportationAnchor` (Verd vs. Bloquejat) | Porta amb `HingeJoint` i Trampolí Elàstic |
| :---: | :---: |
| ![TeleportationArea i Anchor](Documentation/Sprint2_Evidencies/04_TeleportationArea_i_Anchor.png) | ![Porta HingeJoint](Documentation/Sprint2_Evidencies/05_Porta_HingeJoint_i_Obstacles.png) |

| Trampolí elàstic impulsant cap a la Plataforma Alta (`1,80 m`) | Teletransport oficial XRI al joc principal (`Restaurant.unity`) |
| :---: | :---: |
| ![Trampolí Elàstic](Documentation/Sprint2_Evidencies/06_Trampoli_Plataforma_Elastica.png) | ![Teletransport Oficial Restaurant](Documentation/Sprint2_Evidencies/07_Restaurant_Teleport_Oficial_XRI.png) |

### 2. Valoració comparativa dels sistemes de locomoció i comoditat

| Sistema de locomoció | Facilitat d'ús | Precisió | Comoditat | Mareig / Cinetosi | Situacions més adequades |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Moviment continu SENSE vinyeta** (`ContinuousMoveProvider`) | **Molt alta** | **Molt alta** | **Baixa – Mitjana** | **Alt** (flux òptic perifèric intens) | Usuaris experts en VR en entorns amb rampes contínues. |
| **Moviment continu AMB vinyeta** (`TunnelingVignetteController`) | **Molt alta** | **Alta** | **Mitjana – Alta** | **Baix – Moderat** (oclusió perifèrica `aperture = 0,62`) | Exploració contínua per rampes, portes físiques i obstacles. |
| **Gir per intervals** (`SnapTurnProvider` `45°`) | **Alta** (`debounce = 0,45 s`) | **Mitjana – Alta** | **Molt alta** | **Molt baix** | Gir recomanat per defecte quan es juga assegut o amb poc espai. |
| **Gir continu** (`ContinuousTurnProvider` `60°/s`) | **Alta** | **Alta** | **Baixa** | **Molt alt** | Només com a opció avançada desactivada per defecte. |
| **Teleportation Area** (`TeleportationArea`) | **Alta** | **Alta** | **Excel·lent** | **Nul (0% mareig)** | Desplaçament lliure per sales i passadissos. |
| **Teleportation Anchor** (`TeleportationAnchor`) | **Molt alta** | **Màxima** (`TargetUpAndForward`) | **Excel·lent** | **Nul (0% mareig)** | **Estacions de treball fixes** (rostidors de döner, caixa, taula de tall, miradors). |

---

## 3. Informe de verificació automatitzada (`Testing_Report.txt`)

Totes les comprovacions s'executen i verifiquen des del menú **`BRASA → 08 · Provar Sistemes de Locomoció i Interaccions + exportar evidències`** ([`Documentation/Sprint2_Evidencies/Testing_Report.txt`](Documentation/Sprint2_Evidencies/Testing_Report.txt)):

```text
[PASS] Restaurant.unity (Joc principal): Nomes Teletransport Oficial XRI actiu (1 TeleportationArea + 4 TeleportationAnchors). Sense moviment continu ni gir artificial.
[PASS] LOCOMOCIO 1-4: 3 Plataformes, 3 Rampes, 4 Obstacles, Porta HingeJoint, Trampoli Elastic, ContinuousMove (2,65 m/s) + TunnelingVignette, SnapTurn (45°), ContinuousTurn (60°/s), 4 TeleportationAreas i 4 TeleportationAnchors.
[PASS] INTERACCIO 2 (3 Cubs XRGrabInteractable): Cub 1 (Direct/Instantaneous, mask=Default), Cub 2 (Ray/Kinematic, mask=RayGrab) i Cub 3 (Visual/VelocityTracking + Throw, impacta bitlles desplaçant-les 0,43 m).
[PASS] INTERACCIO 3 (XRSimpleInteractable): Boto Virtual activat (esdeveniments Hover/Select/Activate), encenent 'Llum Escena · PointLight' (intensity=2,8).
[PASS] INTERACCIO 4 (XRPokeInteractor + Canvas World Space): Boto UI premut per contacte directe sense raig (TrackedDeviceGraphicRaycaster + XRUIInputModule), canviant el color del Totem i actualitzant el text UI.
[PASS] INTERACCIO 5 (XRSocketInteractor): 'Peca Encaix' encaixada al 'SocketAttachTransform' pos=(1,33, 1,00, -3,85) amb InteractionLayerMask='SocketPiece'.
[PASS] INTERACCIO 6 (Ampliacions Opcionals): 1) Manipulacio amb dues mans (SelectMode=Multiple + XRGeneralGrabTransformer amb Two-Handed Scaling 0.5x..2.2x), 2) Palanca restringida a 1 eix (HingeJoint [-45°, 45°]), 3) Escala amb 4 ClimbInteractables + ClimbProvider, 4) UI World Space amb Raig + Esdeveniments Hover/Select/Activate.
```
