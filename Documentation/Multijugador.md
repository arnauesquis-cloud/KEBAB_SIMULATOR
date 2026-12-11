# Multijugador (escena `Testing_Online`)

Dos jugadors (fins a 4) a la mateixa WiFi. Un fa de **host** (servidor i jugador alhora) i l'altre s'hi **uneix per IP**.

| Paquet                                                | Versió |
| ----------------------------------------------------- | ------ |
| Netcode for GameObjects (NGO)                         | 2.13.2 |
| Unity Transport                                       | 2.7.4  |
| Multiplayer Play Mode (només proves)                  | 2.0.2  |
| XR Interaction Simulator (mostra d'XRI, només proves) | 3.3.2  |

Són les versions que fixa l'editor 6000.3.24f1. NGO 3.x demana Unity 6000.7.

## 1. Com funciona

```
   VISOR A (host)                                VISOR B (client)
   servidor + jugador        UDP 7777            jugador
   ┌───────────────────┐  ◄──────────────►  ┌───────────────────┐
   │ XR Origin A       │                    │ XR Origin B       │   no surt del visor
   │ avatar A (mana A) │ ────────────────►  │ avatar A (còpia)  │
   │ avatar B (còpia)  │ ◄────────────────  │ avatar B (mana B) │
   │ cubs (mana qui    │ ◄───────────────►  │ cubs (mana qui    │
   │  els té)          │                    │  els té)          │
   └───────────────────┘                    └───────────────────┘
```

- **Cadascú mou el seu XR Origin.** Teletransport i locomoció són locals, sense esperar la xarxa (una espera marejaria).
- **Només viatja el resultat:** la posició del cap i de les mans, 30 cops per segon, amb interpolació.
- **El host decideix** qui entra i qui té cada objecte.

### Què se sincronitza

| Es veu als dos visors      | És local de cada visor                                  |
| -------------------------- | ------------------------------------------------------- |
| Cap i mans de cada jugador | XR Origin, càmera, teletransport, vinyeta               |
| Cub 01, Cub 02 i Cub 03    | Color del Cub 03 (hover / agafat)                       |
| Peça del receptacle        | Botó i llum, pantalla Poke i tòtem                      |
| Les 3 bitlles              | Porta, palanca, trampolí, escala i objecte de dues mans |
|                            | Pa, salses i carn · dits animats · veu                  |

### Scripts (`Assets/Kebab/Scripts/Network/`)

| Script | Què fa |
| --- | --- |
| `NetworkSession` | Obre, uneix i tanca la partida. L'únic que crida `StartHost` / `StartClient` / `Shutdown`. |
| `IConnectionMethod` · `DirectIpConnection` | Com s'hi arriba. Per afegir Relay: classe nova i `UseConnectionMethod(...)`. |
| `LocalAddress` | Troba la IP pròpia. |
| `NetworkMenuUI` | Panell World Space amb teclat numèric. |
| `NetworkAvatar` | Copia visor i comandaments a l'avatar propi. El propi no es dibuixa: el cap taparia la càmera per dins. |
| `NetworkPhysicsBody` | Només el propietari calcula la física; als altres visors l'objecte és cinemàtic. |
| `NetworkGrabbable` | Agafar, deixar anar i passar objectes. |
| `LocalSpawnPoint` | Separa els jugadors en entrar. |
| `PcTestBootstrap` | Proves al PC. S'elimina de l'APK. |

L'escena i els prefabs els crea `BRASA → 14`. **`Testing.unity` no es modifica.** Si es regenera amb `BRASA → 07`, cal tornar a executar el 14, fer commit i que els dos jugadors tinguin el mateix commit.

### Agafar un objecte

1. El visor el mou **a l'instant** i demana permís al host.
2. El host apunta qui el té i li dona la **propietat** (`ChangeOwnership`).
3. En deixar-lo anar queda lliure, però l'últim que l'ha tingut **en conserva la propietat** i en calcula la física. Així el llançament surt amb la velocitat real de la mà.

**I si els dos l'agafen alhora?** Guanya la primera petició que arriba al host; a l'altre se li deixa anar de la mà. Mentre algú el té, ningú el pot prendre: per passar-lo, un el deixa i l'altre l'agafa. El host té avantatge en un empat perquè la seva petició no viatja per la xarxa.

**I si algú es desconnecta amb un objecte a la mà?** Torna al host i queda lliure (`DontDestroyWithOwner`).

**El receptacle** existeix als dos visors, però només actua el del propietari de la peça. Si actuessin tots dos, tots dos la mourien.

**Les bitlles** passen al propietari del Cub 03, perquè el xoc es calculi en un sol visor.

### Decisions que convé saber explicar

| Problema | Solució |
| --- | --- |
| XRI treu l'objecte del seu pare en agafar-lo, i NGO ho considera un error | `AutoObjectParentSync = false` i posició en coordenades de món |
| XRI, en deixar-lo anar, restaura l'estat cinemàtic que hi havia: l'objecte flotaria | `AutoUpdateKinematicState = false`; ho decideix `NetworkPhysicsBody` |
| En reconnectar quedarien dos `NetworkManager` | Es destrueix el vell, s'espera i es recarrega l'escena |
| Un teletransport interpolat faria volar l'avatar per l'escena | `NetworkTransform.Teleport` si el salt supera 0,5 m |
| El prefab creat per codi es desa amb hash 0 | El menú 14 el recalcula i falla si continua a 0 |

## 2. Com provar-ho

### A · Dos Quest

1. Els dos amb el **mateix commit**: `BRASA → 15 · Crear APK multijugador (surt a `Builds/Quest3/BrasaOnline.apk`). Té el mateix identificador que el joc i **el substitueix al visor**. La build deixa Unity en plataforma Android; per tornar a Windows: *File → Build Profiles → Windows → Switch Platform*.
2. Instal·la'l als dos visors: `adb install -r Builds/Quest3/BrasaOnline.apk`.
3. Els dos a la mateixa WiFi.
4. Al primer: panell → **HOST**. Dicta la IP que hi surt.
5. Al segon: escriu la IP amb el teclat del panell → **UNIR-SE**.

### B · Un Quest i un PC

Host al PC (editor amb Quest Link o build de Windows) i client al visor, o al revés. Cal obrir el port al tallafoc del PC (apartat 3).

### C · Només un PC, sense visors

`BRASA → 16 · Crear build Windows`. Després, en dues consoles de PowerShell des de la carpeta del projecte:

```powershell
.\Builds\Windows\BrasaOnline.exe -novr -host -screen-fullscreen 0 -screen-width 960 -screen-height 600
.\Builds\Windows\BrasaOnline.exe -novr -client 127.0.0.1 -screen-fullscreen 0 -screen-width 960 -screen-height 600
```

També es pot fer de host amb l'editor (Play a `Testing_Online`) i només obrir el segon. Sense visor apareix el **simulador d'XRI**, amb l'ajuda de tecles en pantalla; el panell també funciona amb el ratolí. La tecla `H` fa dues coses: moure el cap al simulador i canviar Mando/Mà.

### D · Multiplayer Play Mode

`Window → Play Mode → Scenarios`: crea un escenari, marca **Editor** i afegeix una instància amb **+** a *Additional Editor Instances*. Obre `Testing_Online`, tria l'escenari i prem Play. La instància addicional no fa servir VR, així que no pren el visor a l'editor principal.

### Per agafar objectes amb la mà

Cal **Mode Mà**: botó `CANVIAR MANDO / MÀ` del panell (o B/Y). En Mode Mando només s'agafen a distància, amb el raig, el Cub 02 i el Cub 03.

## 3. Xarxa i tallafoc

- Port **UDP 7777**, només cal obrir-lo al **host**. Al Quest no cal fer res.
- Android: l'APK porta el permís d'Internet (`ForceInternetPermission`). Sense ell no hi ha xarxa ni en local.
- Windows: la primera vegada surt un avís del tallafoc; accepta **Xarxes privades**. Si no surt, PowerShell **com a administrador**:

```powershell
New-NetFirewallRule -DisplayName "BRASA Online (UDP 7777)" -Direction Inbound -Protocol UDP -LocalPort 7777 -Action Allow -Profile Private
```

La WiFi ha d'estar marcada com a **Privada** a Windows.

## 4. Errors habituals

| Què passa | Causa probable i solució |
| --- | --- |
| «No s'ha pogut connectar amb…» al cap de 10 s | IP mal escrita, WiFi diferent, o tallafoc del host |
| Tot sembla correcte i no connecta (institut) | La WiFi aïlla els aparells. Fes servir el punt d'accés d'un mòbil |
| «No s'ha pogut obrir el port» | Ja hi ha una altra partida oberta en aquest PC |
| Connecta i es talla de seguida | Versions diferents: mateix commit i APK nou als dos |
| La IP mostrada no és de la WiFi | VPN activa: desactiva-la |
| No puc agafar el Cub 01 ni la peça | Estàs en Mode Mando: canvia a Mode Mà |
| Es talla quan em trec el visor | El Quest pausa l'app; als 15 s es dona per perduda. Torna a unir-t'hi |
| A l'editor no canvia res del que he tocat a `Testing` | Torna a executar `BRASA → 14` |
| Git mostra fitxers d'URP o XR modificats després d'una build | Els reescriu Unity en compilar (també pot crear `.utmp/` i `OpenXR Editor Settings.asset`). No els pugis |

## 5. Checklist de prova amb visors

Marca cada línia als **dos** visors.

| # | Acció | Resultat esperat | ✔ |
| --- | --- | --- | --- |
| 1 | A prem HOST | El panell mostra HOST ACTIU, la IP i Jugadors 1/4 | ☐ |
| 2 | B escriu la IP i prem UNIR-SE | B veu CONNECTAT i el ping; A veu 2/4 | ☐ |
| 3 | Els dos miren al voltant | Apareixen separats; cadascú veu el cap i les mans de l'altre i **no** el seu cap | ☐ |
| 4 | B mou el cap i les mans | A ho veu suau, sense salts | ☐ |
| 5 | B es teletransporta | A el veu aparèixer al lloc nou, sense travessar l'escena | ☐ |
| 6 | A agafa el Cub 01 (Mode Mà) | A B el cub es mou amb la mà d'A | ☐ |
| 7 | B intenta agafar el cub que té A | No pot | ☐ |
| 8 | A el deixa anar i B l'agafa | B el mou i A ho veu | ☐ |
| 9 | Igual amb el Cub 02 (raig) i el Cub 03 | Igual | ☐ |
| 10 | B llança el Cub 03 contra les bitlles | Els dos veuen caure les mateixes bitlles | ☐ |
| 11 | Els dos agafen el mateix cub alhora | Només un se'l queda | ☐ |
| 12 | A encaixa la peça i B la treu | Encaixa als dos visors; B se l'emporta | ☐ |
| 13 | B es desconnecta amb un cub a la mà | A A el cub cau i es pot agafar | ☐ |
| 14 | B torna a entrar | Veu els cubs on són ara | ☐ |
| 15 | A prem DESCONNECTAR | B torna a DESCONNECTAT sense penjar-se; els dos poden tornar a jugar | ☐ |
| 16 | 5 minuts jugant | Sense estrebades (mesurar amb Unity Profiler o OVR Metrics) | ☐ |

## 6. Què s'ha comprovat i què no

**Comprovat automàticament** (1/12/2026): dos processos de Windows sense VR al mateix PC (`127.0.0.1`), host i client, amb agafades fetes per codi. 146 comprovacions correctes: connexió, avatars, punts d'aparició, agafar / moure / deixar anar els 3 cubs i la peça des dels dos costats, intent de robatori, 5 agafades simultànies, llançament, bitlles, receptacle, desconnexió amb objecte a la mà, reconnexió, tancament del host i IP incorrecta. La prova era temporal i no és al repositori.

**Build de Quest:** `BRASA → 15` genera l'APK sense errors (IL2CPP, ARM64, 40,7 MB, uns 13 minuts la primera vegada). S'ha comprovat que porta el permís d'Internet i que el simulador no hi és (només queden dos scripts, sense cap asset). **No s'ha instal·lat en cap visor.**

**Pendent de provar:** visors reals, WiFi real, latència, rendiment, agafar amb els botons dels comandaments, prémer el panell amb raig i poke, Multiplayer Play Mode, més de 2 jugadors i partida plena.
