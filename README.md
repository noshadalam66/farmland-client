# FarmLand Empire client

One Unity 6.3 LTS project for Android, iOS and web. This bootstrap pins the editor and declares URP and Input System dependencies.

1. Install Git LFS and run `git lfs install`.
2. Add this directory to Unity Hub and open it with Unity 6000.3.0f1.
3. Install Android, iOS and Web build support as needed. Use macOS with Xcode to sign and build the iOS app.

Commit Unity-generated asset metadata alongside its assets. The first gameplay milestone adds an isometric URP scene and a shared farm save flow through `farmland-api`.

Open pull requests against `main` after the initial bootstrap.

## Starter farm networking

`StarterFarmApi` loads the authenticated farm and submits `plant` and `harvest`
commands through Unity coroutines. Pass a current Firebase ID token from the
platform's sign-in layer. The API client keeps the token on the request and
supports HTTPS, with HTTP allowed for loopback development.

Build a command from the latest server revision, then keep the same
`FarmCommand` instance if retrying after a lost response. Refresh the farm
after a successful retry before rendering, since replay returns the original
committed snapshot. On HTTP 409 use the returned state to reconcile the UI.
On HTTP 401 refresh sign-in before retrying the same pending command.

The session layer will supply tokens, and the first playable scene will render
the plot, server countdown, and wheat inventory.

## Phase 1 farm prototype

1. Enable the Email/Password provider in Firebase Authentication. Use one
   Firebase project for the client and API.
2. Start the farm API with the merged database migrations and Firebase project
   settings. Set `WEB_ORIGIN` on the API for a browser build.
3. In Unity, choose **FarmLand → Create Starter Farm Scene**. On the selected
   **Starter Farm Screen** object, set the API origin and Firebase Web API key.
   Use an HTTPS API origin for devices. Loopback HTTP is supported by the client
   for local testing where Unity platform settings allow it.
4. Enter Play Mode and choose **Create account** with an unused email, or
   choose **Sign in** with an existing account. Plant wheat, wait for the server countdown,
   harvest, and refresh to see the confirmed inventory.
5. Add the generated scene to the build profiles for Android, iOS, and Web.
   Use the same account across all three to check farm handoff.

With the crop-variety API and database migration 000005, an empty plot offers
wheat, corn, and rice. Inventory displays the server totals for all three, and
planted plots show the crop name and server countdown. Older backends continue
to show wheat and accept the existing default plant command. With migration
000006 and the market API, the farm shows the coin balance and server prices,
and sells one harvested unit per action. With migration 000007, earnings can
unlock one expansion. Use the plot selector to independently plant and
harvest the starter and expansion plots. Regenerate the starter scene if
needed to show the second plot and its crop marker. The farm screen guides
new players from planting through buying the expansion using saved progress.

With migrations 000008–000009 and the livestock API, open **Livestock** in
the starter farm. Buy goats or chickens with farm coins, feed each animal
one wheat, and collect the product after the server countdown. The roster
and product inventory are saved to the account. With migration 000010,
open **Breeding** to choose parents, follow the countdown, and collect the
offspring. Open **Family tree** under **Livestock** and select an animal to
follow its recorded maternal and paternal branches.

With migration 000011, open **Grain mill** to buy the building, start a wheat
batch, collect flour after the countdown, and sell it at the server price.

With migration 000012, open **Harvest leaderboard** to view the top farms
and your rank. Your farm starts hidden. Join to participate under the
server-generated alias or hide your farm again from the same panel.

The scene generator creates a fixed isometric test map. Authentication uses
Firebase's email/password and token exchange REST endpoints. Sessions are
kept in memory for this prototype. Closing the app requires signing in again,
and signing in reloads the saved farm from the server.

## Phase 2 terrain preview

Generate a pilot terrain package with the GDAL exporter in `farmland-api`.
In Unity, choose **FarmLand → Preview Terrain Package** and open its
`manifest.json`. The editor opens a temporary preview scene with a mesh for
each chunk. The meshes are generated in memory and intended for inspection
in the Scene view. Reopen the manifest to regenerate the preview.

The runtime mesh builder maps east to Unity X and north to Unity Z, with
elevation as Unity Y in meters. Adjacent meshes place shared edge samples
at the same coordinates. The current preview calculates lighting normals
per mesh, so lighting can differ along chunk boundaries.

### Load a pilot world in Play Mode

Use **FarmLand → Create Starter Farm Scene** to generate a scene with the
world controls, then configure and sign in as described above. The API must
include world migrations 000003–000004 and use the same terrain directory as
the pilot worker.

1. Open **Pilot world**. Enter coordinates covered by the configured source
   raster, select 1, 4, or 9 km², and request terrain.
2. Run the API repository's terrain worker. Keep the world panel open to
   see generation status and watch the terrain tiles appear as they download.
3. Close **Pilot world** to return to the fixed starter-farm view.

The pilot selector takes numeric coordinates. It loads every chunk for the
selected bounded area and scales the preview to fit the starter camera.
To verify recovery, interrupt a tile request briefly and confirm that the
client retries that asset and continues to the next tile. If all retries
fail, the starter farm returns and **Check world** can reload the terrain.

If the pilot worker exports a water mask, the generated starter scene
downloads each mask and uses a separate blue material for faces whose vertices
are mostly classified as water. The material follows the elevation mesh.
This provides a classification preview without changing terrain heights.
Older scenes can assign a **Water Material** on Starter Farm Screen, or be
regenerated. Elevation-only packages and the editor mesh preview continue
to work without the optional mask.

### Google Maps in the Unity Web pilot

To enable **Choose on map** in the Web build, enable Maps JavaScript API in
the Google Maps project and set **Google Maps Browser Key** on Starter Farm
Screen. Restrict the browser key to the deployed Web origin and Maps
JavaScript API. The game requests terrain only after the player confirms the
coordinates and area in Unity. Google map tiles remain in the picker. The
terrain worker uses the separately sourced elevation and water datasets.

The picker opens at the San Francisco pilot center. Enable Google Geocoding
for the restricted browser key to search for a city or region. Search
moves the map and the player still clicks to select a world center.
The picker outlines the approximate
footprint for the size selected before opening the map. All platforms can fill
the coordinate fields with **Use San Francisco test area**. The preset uses
the center documented in the terrain worker setup.

## Starter settlement

With migration 000013 and the town API, open **Settlement** after buying the
farm expansion. Build the road, then cottages. Refresh the farm to check the
growing resident count. This panel shows the saved settlement state.
Regenerate the starter scene to see the road and cottages in fixed slots
along the farm edge. They reappear after sign-in based on the saved building
counts. Terrain mode continues to show the geographic pilot separately.

With migration 000014, the panel also supports a water tower, workshops,
schools, and clinics and displays server-calculated service coverage and
wellbeing. Regenerate the starter scene to show saved service buildings
in fixed slots along the other side of the farm. The game panel scrolls
when expanded controls exceed the available height.

With migration 000015, **Settlement → Daily supply orders** offers wheat,
flour, and milk deliveries as more residents arrive. The board resets at
midnight UTC, and completed deliveries credit the farm coin balance.

## Reproducible pilot builds

### Phase 18 staging builds

The `Phase 18 staging builds` workflow runs on `main` using a macOS runner
labelled `farmland-unity`. Install the project’s Unity version with Android,
iOS and WebGL support, an Android JDK, and Xcode. Configure the GitHub
`staging` environment with the build variables:

| Platform | Configuration |
| --- | --- |
| All | `FARMLAND_UNITY_EDITOR`, `FARMLAND_API_ORIGIN`, `FARMLAND_FIREBASE_WEB_API_KEY`, `FARMLAND_FIREBASE_AUTH_DOMAIN` |
| Web | `FARMLAND_GOOGLE_MAPS_BROWSER_KEY` for the optional map picker |
| Android | `FARMLAND_ANDROID_APP_ID`, `FARMLAND_ANDROID_KEYSTORE` (absolute runner path), `FARMLAND_ANDROID_KEY_ALIAS`; store `FARMLAND_ANDROID_KEYSTORE_PASSWORD` and `FARMLAND_ANDROID_KEY_PASSWORD` as staging environment secrets |
| iOS | `FARMLAND_IOS_APP_ID`, `FARMLAND_IOS_TEAM_ID`, `FARMLAND_IOS_EXPORT_OPTIONS` (absolute plist path on the runner); install the matching signing certificate and provisioning profile |

The workflow uploads an Android AAB, an iOS IPA, and a WebGL player as
separate artifacts. Use the Play internal track and the provisioning method
specified by the iOS export options to install the mobile builds. Deploy
the WebGL artifact to the staging HTTPS origin. Use the three builds to run
the same-account checks in the API repository’s Phase 18 staging runbook.

Use a licensed Unity 6.3 editor with the target's build support installed.
For WebGL provider sign-in, set `FARMLAND_FIREBASE_AUTH_DOMAIN` to the Firebase
project's Auth domain. Enable Google and Apple in the same Firebase project
and add the web build's hostname to Firebase Authorized Domains. Configure
the Apple Services ID and register the Firebase Auth handler URL with Apple
before enabling Apple sign-in. Accounts use the same Firebase UID across
clients when signing in to the same Firebase identity.

Set `FARMLAND_API_ORIGIN` and `FARMLAND_FIREBASE_WEB_API_KEY`. For the Web map
picker, optionally set `FARMLAND_GOOGLE_MAPS_BROWSER_KEY`. Use public client
configuration values and keep service credentials on the backend.

From the client checkout, run the Unity executable. Replace `WebGL` with
`Android` for a test APK, or `iOS` for an Xcode project.

```sh
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD" -buildTarget WebGL \
  -executeMethod FarmLand.Empire.Editor.PilotBuild.Build -logFile -
```

Each run uses an isolated directory under `Builds/Pilot/`. The build creates
its configured starter scene temporarily, then removes it from the project.
For web, serve the output on the origin configured in the API's `WEB_ORIGIN`.
For iOS, use macOS and Xcode to sign and install the exported project.

Use a test account on all three builds. Plant on Android, verify the same
plot and countdown on web, harvest on iOS, then reopen Android and verify
one unit was credited. Run the test on a farm with an empty selected plot.

### Release build artifacts

Use the same batch-mode command and target modules with
`-executeMethod FarmLand.Empire.Editor.PilotBuild.BuildRelease`.
Set `FARMLAND_API_ORIGIN` to the deployed HTTPS API and use the Firebase key
for that environment. Outputs are under `Builds/Release/`.

- **WebGL** produces the static player. Serve it over HTTPS and configure
  the API's `WEB_ORIGIN` to match the deployed web origin.
- **Android** produces an AAB. Configure the project's application ID and
  release signing before uploading the bundle to Google Play internal testing.
  Use the pilot APK for direct device installation.
- **iOS** exports an Xcode project locally. The staging and production workflows archive it and export a signed IPA.

Verify the same-account handoff against the same deployed API and Firebase project.

### Phase 21 production builds

Run **Phase 21 production builds** from **Actions** on `main`. It uses the
same signed build workflow as staging with the `production` GitHub
environment. Configure that environment using the staging table above,
with the production API and Firebase project, app IDs, signing credentials,
and iOS export options. Use the same workflow run for the Android AAB, iOS
IPA, and WebGL player. Download and retain the artifacts with their source
commit before distributing them.

Use staging builds for the cross-platform save, device performance, and
recovery checks. For the production candidate, verify the app identifiers
and store signing, confirm the production WebGL host serves the complete
player over HTTPS, and repeat the same-account handoff against the
production release candidate. Building the packages does not publish them
to the stores or the WebGL host.

### Phase 2 release acceptance

Download the staging terrain package using the API repository's
`test/phase-two-acceptance.mjs` and set `FARMLAND_TERRAIN_PACKAGE` to its
directory. Use a newly generated 9 km² world to check tile digests.
For Lake Natoma, select latitude `38.644`, longitude `-121.18` and set
`FARMLAND_TERRAIN_PILOT=lake-natoma` when downloading the package. Run the
Unity mesh check for each pilot before testing the release clients.

```sh
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" \
  -executeMethod FarmLand.Empire.Editor.PhaseTwoAcceptance.VerifyTerrain -logFile -
```

In each release client, sign in to the same acceptance account and open
the saved 9 km² San Francisco world. Verify that all nine tiles render,
land and water are visible, and the saved location and source identifiers
agree across platforms. On a separate test account, request an uncovered
area, verify the coverage message, and replace it with the San Francisco
selection. During a terrain download, briefly interrupt connectivity to
verify the retry, then repeat with a sustained interruption to verify that
the starter farm returns and **Check world** can recover the world.


### Phase 3 release acceptance

The release build verifies plot selection geometry and the growing and
harvest-ready states for wheat, corn, and rice before packaging the scene.
A failed check stops packaging. The API repository's real crop timer test
covers the saved state and economy. Use the steps below to verify the
player flow on Android, iOS, and web.

1. On a fresh account, use the starter voucher to buy the first parcel.
   Confirm the voucher is consumed and the coin balance is unchanged.
   Plant rice in the starter plot. Close the game before it
   matures. Reopen with the same account after two minutes and harvest rice.
2. Sell it and verify that the balance increases at the listed market price
   and the inventory decreases by one. Buy the expansion with the proceeds.
3. Plant wheat on the starter plot and corn on the expansion. Check that
   both statuses are visible and each uses its own countdown. Select the
   expansion, water and fertilize the corn, and verify the yield estimate
   increases to two. Toggle **Show farming guide** to hide and restore the
   starter hints. In a newly generated scene, check that the crops look distinct, grow above the soil,
   and show a harvest marker when ready. Use **Select on farm** to tap or
   click each plot and verify the plot selector and farming controls match
   the chosen plot. The dropdown also works in existing scenes.
4. Return when both crops are ready. Harvest the starter plot and confirm
   the expansion still shows corn and its saved treatments. Harvest corn
   and verify one wheat and two corn are available in the market. Sign in on another platform and confirm that
   the empty plots, inventory, and wallet match.

### Phase 4 release acceptance

Use the API with migration 000024 applied. On the same account across
Android, iOS, and web:

1. Buy a goat and a chicken. Feed each one wheat and water the chicken
   before its timer ends. Leave the game during production, then return
   to collect one milk and two eggs. Verify the stock and coin balance
   after selling one of each.
2. Buy another chicken of the opposite sex. Select the pair and incubate
   one egg. Confirm the egg is consumed, then collect the chick and open
   its **Family tree**. Confirm both parent records and the offspring
   entry on the parents' profiles after signing in on another platform.
   Verify the chick's maturity countdown and check that the breeding panel
   rejects a pair with shared ancestry.
3. Buy the grain mill. Start a batch using two wheat and collect the
   flour when ready. Sell the flour and confirm the updated inventory
   and balance on another platform.

### Phase 5 release acceptance

Use the API with migration 000025 applied.

1. Buy a grain mill and produce flour. Collect milk and eggs from
   livestock and confirm the totals in **Warehouse inventory**.
2. Buy the bakery, start a batch, then select **Queue another loaf**.
   Verify that each batch consumes one of each ingredient. Open the same
   account on another platform and confirm both countdowns. Return when
   both are ready and collect two loaves in order.
3. Sell one loaf and, with five town residents, deliver the other to
   the bread supply order. Verify the quoted reward, wallet change and
   filled status. Weekend UTC orders show a higher reward.
4. Fill starter bread storage, finish another batch, and verify that it
   stays ready until storage is freed or upgraded. Purchase the upgrade
   and confirm the increased capacity from another platform.

### Phase 6 release acceptance

Apply migration 000026. Open **Settlement** after buying the farm expansion.

1. Build a road, cottages, and a road extension. Verify that rowhouses
   require spare water, power, and wastewater capacity.
2. Install utilities and build a rowhouse while leaving one of the
   workshop, school, or clinic unbuilt. Confirm the pending housing
   message names the missing service. Build it and confirm the first
   resident arrives after 60 seconds.
3. Confirm the cottage and rowhouse counts, then sign in on another
   platform and check residents, buildings, wallet, and daily orders.
4. Build a hospital after the clinic and add a park after the road
   extension. Confirm the healthcare, recreation, and wellbeing changes.
   Regenerate older Unity scenes to see all infrastructure models.

### Account profile

With migration 000021 and the profile API deployed, open **Player profile**
to set a display name and farm name. Open the panel on another device to
load the same names. A stale edit shows the saved values without replacing
a newer edit. The profile names are private and independent of the public
leaderboard alias.


### Phase 1 reconnect acceptance

With a confirmed farm loaded, disconnect the device and select **Refresh
farm**. The last confirmed state stays on screen with a read-only notice
and its UTC sync time. Farm actions remain unavailable. Restore the
connection and verify that a read retries automatically after a temporary
failure, updates the farm, and restores the controls. Signing out clears
the in-memory snapshot.

To check an interrupted save, have a staging proxy drop the response after
the API commits a plant or harvest command. Restore connectivity and select
**Retry action**. The client reuses the same command ID and then fetches the
latest farm. Confirm that the result appears once and that progress made
from the same account on another platform is preserved.

Newly generated terrain shows elevation range, steep ground, and estimated
water coverage as soon as the manifest is loaded. Older saved worlds can
still load without the overview.


### Phase 2 terrain navigation

Open a generated 4 or 9 km² world with elevation overview metadata. The
initial camera focuses on the center and downloads the tiles that intersect
the view. Select a different minimap tile to download missing terrain. The
previous scene stays visible until the new window is ready. Client meshes
outside the window are released and their validated bytes can be reused
during the session. **Show whole world** fetches any remaining tiles.

Verify on Android, iOS, and web that a 9 km² world starts with fewer than
nine tile requests, that moving the view fetches missing tiles, and that
an interrupted download keeps the previous view visible. Closing restores
the original camera and clears the session cache. Older manifests without
elevation range metadata use the full overview on entry.

Select a center and size, then use **Preview terrain** to check the sampled
elevations, steep ground, and water coverage before requesting generation.
The preview checks the backend's configured datasets. Changing the center
or size clears the preview so the previous result cannot be mistaken for
the new area.

For a custom boundary, choose **Custom** and enter a square side of
500–3000 metres. Choose a center on the map or enter coordinates and
preview the terrain. Verify the map outline and preview area, then
generate and reopen the world from the same account on another platform.
The 1, 4, and 9 km² presets still work. Custom worlds require the
updated client on each platform.

New worlds with a verified starter site open at the playable farm on the
generated terrain. Plant, harvest, and manage the same saved farm, then
use the minimap to explore and **Focus farm** to return. Close the world
view to restore the original scene placement and camera. Older worlds and
areas without a verified site remain available for terrain inspection.


### Phase 7 platform and live-ops acceptance

- On WebGL, Android, and iOS, enable **Larger text**, restart, and verify
  the setting persists and the scrollable HUD works at the smallest
  supported viewport. Check keyboard navigation on desktop WebGL.
- Verify that usage counts are off by default. Opt in and confirm one
  farm-open event on sign-in. Opt out and confirm future sign-ins send
  no event. The choice is stored on the device.
- Force an API error and verify the farm displays a selectable support
  reference. Find that request in the server logs and verify the field
  clears on a successful refresh.
- Profile the 9 km² world, first load, peak memory, and steady-state frame
  rate on the device matrix. Target at least 30 FPS on supported mid-range
  phones. Repeat after pausing and restoring the app.
- Complete the staging account handoff and verify Play internal testing,
  TestFlight, and the WebGL release artifact with production signing,
  privacy disclosures, and store metadata before submitting to stores.

### Phase 8 shared-account baseline

Build WebGL, Android, and iOS from the same revision with the release
instructions above. Use one dedicated staging account throughout the
handoff. Generate a world and plant a crop on Android, then verify the
same terrain, countdown, wallet, and inventory on WebGL and iOS. After
the crop matures, harvest it on iOS and confirm the inventory change
once on Android and WebGL after signing in again.

Use the API repository's `test/phase-eight-acceptance.mjs` to compare
three independently authenticated sessions and the downloaded terrain
bytes. Record the client revision, platform and OS versions, and the
staging deployment tested. Keep device credentials and ID tokens out
of the acceptance record.

### Phase 9 world creation and terrain inspection

Cancel a queued or generating terrain request from the world panel.
Confirm the request shows as cancelled, then choose an area and submit a
new request on the same account. Check that the old attempt does not load.

In a newly generated world, select a tile from the minimap to inspect the
sampled elevation range, steep land, and water coverage for that tile.

Before requesting a world, use **Preview terrain** to inspect a rotatable
relief of the selected boundary. Water appears in blue where a mask is
available. The relief uses a coarse sample and scales elevation for
visibility. Changing the coordinates or size clears the previous view.

In a newly generated world, open **World land parcels** and refresh the
list. After buying the regular farm expansion, buy an available parcel.
Check the wallet change and confirm the parcel remains owned after signing
in on another platform. Parcel purchase reserves land for later field and
construction mechanics. Older worlds without a parcel grid remain playable.

New worlds show distance to the nearest water sample inside the playable
area. When a road layer is configured, the parcel list also shows distance
from the parcel center to the nearest mapped road within 1 km.

When a land-cover dataset is configured, verify that the preview and saved
world show matching classified sample coverage and the leading terrain
classes. A saved world generated with an earlier catalog continues to load.

The preview and saved world show station climate normals and the pilot
soil reference when the catalog supplies them. In **World land parcels**,
refresh the four-by-four parcel map and select a cell to inspect terrain
and purchase eligibility. The top row is north.

When a parcel soil layer is configured, select a parcel to see its mapped
soil unit at the center. A parcel without an unambiguous match shows
that no soil unit was identified at that point.

Open **Supported terrain regions**, load the list, and select a center.
Verify the coordinates change and preview the chosen area. A deployment
using single-source settings still accepts manual coordinates.

Configured regional biome labels appear with terrain source details.
With the cloud terrain backend enabled, verify a saved world loads via
a signed link and that an expired link falls back to the signed-in API
download. Repeat on WebGL, Android, and iOS.

### Phase 10 field queue acceptance

On an occupied plot, choose a crop and select **Queue selected crop after
harvest**. Check the queue on another device. Clear it and queue again,
then harvest the current crop and verify the next one starts automatically.
Verify that the starter and expansion queues can be edited independently.

Sign in or resume the app with a mature crop or finished production
batch. **Ready on your farm** lists the items the server reports ready.
Select **Continue** to dismiss the summary. Open the usual gameplay
controls to harvest or collect.

Own both plots and verify **Plant both plots** appears when both are
empty. Choose a crop and plant, then queue a different crop on one field.
Return when both are mature, use **Harvest both plots**, and verify the
harvest and queued planting on another device.

Choose an expanded crop from the catalogue, harvest it, and verify it
appears in inventory and can be sold. Install irrigation on one owned
plot and verify the other is unaffected. Rotate to a different crop,
fertilize it, and verify its yield estimate. Harvest orchard fruit
without a different queued crop and confirm that it begins regrowing.

Verify that single and bulk planting display the seed cost and account
for available coins. Queue a paid crop, replace it with a cheaper seed, then
clear it and verify the displayed refund. After buying the expansion, hire a
farmhand on a growing crop and verify that the updated timer is visible
after signing in to the same account on another platform.

Check the field condition panel and soil forecast before and after fertilizing.
A summer crop with active pests should show a treatment action and an alert in
the return summary. After buying a tractor, confirm existing timers stay the
same and newly started cycles use the shorter growth time. On touch, select
both fields by tapping each in scene selection mode. On desktop, drag from
one field to the other. Confirm a bulk command applies to both fields.

Check the market lists the server's quoted price for the next crop unit.
Sell a high-grade harvest and confirm the quoted premium is credited once.
Existing, ungraded inventory sells at the base price.

### Phase 11 livestock acceptance

Verify that the livestock panel shows shelter availability, wool stock and
animal health. Build a hatchery after purchasing the farm expansion and mix
feed with corn, barley and soybean. Check that chicken and duck production
updates while the game is open and after signing in from a second platform.
Verify that breeding reserves shelter capacity and the family tree displays
recorded dates and parents after a hatch.

Verify that a mature, idle animal shows processing yield after building
the processor. Confirm the conversion and check that the animal leaves
the active herd while remaining visible in recent pedigree records.
Check the meat sale and the inherited traits on a new offspring's card.

The Factories panel shows recipes, ingredients, operating costs, queue
timers, warehouse capacity and product sale prices. Verify that a queued
batch and its timer are visible from a second session on the same account.

Factory controls also show service prerequisites, maintenance and upgrade
prices. A tier-two factory displays its larger queue and shorter durations.
Use textile output as the input to clothing, and load prepared feed
from the feed mill through the hatchery controls.

Open Farm finances from the market to see the last seven UTC days' revenue,
expenses, refunds, cash flow and estimated inventory value. Check that
selling a crop updates the totals and quoted price when demand changes.

Daily trade contracts show retail, wholesale and export channels and their
unlock requirements. The Factories panel shows the next expiry for each
tracked product. A connected client refreshes when an observed lot expires.

The settlement panel shows city construction prerequisites, apartment
move-in blockers, and the new safety and retail coverage.

Choose a construction site in the settlement panel before building city
facilities. The bridge unlocks east district choices. The panel lists
occupied sites and the weekly operating budget. Funding services can
release apartments whose other move-in requirements are met.

The Farm progression panel displays the server rank, XP and achievement
progress. Check the same account on two platforms after a harvest.

Farm progression also shows upcoming unlocks, quarterly goals, the seasonal
reward and the next prestige milestone. Existing farms retain their access.

The Leaderboards panel lets players browse empire categories and manage
their shared opt-in preference.

Empire leaderboards support live, weekly, monthly and quarterly seasonal
views. Use Previous period to browse history and Current period to return.
Each published view displays its snapshot date in UTC.

### Phase 19 player experience checks

- Open the Farm, Animals, Build, Market and More tabs. Check that switching
  pages leaves the active farm, pending command and selected plot intact.
- Use Tab to focus navigation, then Left, Right, Home and End to change pages.
  Confirm keyboard focus stays visible. On Android and iOS, toggle **Larger
  controls** and verify the controls fit in portrait and landscape.
- Switch **Language / Idioma** from English to Español before and after
  signing in. Verify sign-in labels, wallet, navigation, settings headings,
  help and farming hints, then restart to check the saved preference.
  Detailed panels and service messages still use English.
- Generate a world, complete the starter plot, plant and harvest, and resume
  on each installed client. Capture screenshots of the sign-in screen,
  farm, world picker, livestock, market and settlement for the release record.
- Open **Game info** on web to verify account instructions, release notes and
  issue reporting. Close the dialog using the keyboard and return to play.

### Phase 22 controls and accessibility acceptance

- In **More → Settings**, switch between Low, Medium, and High graphics
  quality, then restart and confirm the choice is retained. Compare shadows
  and anti-aliasing on native and WebGL builds.
- Focus a navigation tab with the keyboard. Verify the default arrow keys,
  change the previous and next shortcuts, and verify wrapping, Home and End,
  and focus behavior. Text inputs should keep normal typing behavior.
- On the farm scene, right-drag and scroll on desktop. On a touch device,
  drag with two fingers to pan and pinch to zoom. Change sensitivity and
  reset the camera. Verify taps and field selection still work, including
  after canceling a gesture. Generated terrain keeps its map navigation.
- Turn up the save sound and commit a farm action. Confirm that a successful
  save has a sound and a written status. Mute the sound, enable high-contrast
  status, and confirm the written result remains visible after another save.
  Repeat after restarting and after switching English and Spanish.

### Phase 23 city planning

In **Build → Settlement**, select a site from the district map or in the
scene. Turn on **Zoning brush**, choose a zone, and tap vacant connected
sites to apply it. Choose **default** to restore a site's original zone.
The bridge crossing and occupied sites keep their existing zoning.

Choose a building to preview its snapped placement and cost. Use
**Rotate 90°** on a selected site, then confirm to commit the building
and its orientation. **Roads and utilities** shows district road access
and settlement-wide water, power, and sewage capacity against housing
demand. Opening it colors the site markers to show connection and capacity.

Deploy database migration 000064 before the matching API. Older layouts
use their original site zoning and a zero-degree orientation.

### Phase 24 regional gameplay

Open a world in a configured region to see its simulated forecast in the
farm tab. Regional hazards slow newly planted crops without disturbing
already saved timers. In a coastal world with an owned starter parcel,
open **Coastal activities** to fish and sell once per UTC day, or build a
shellfish farm and seed and sell batches. Storm days pause fishing and
seeding. A ready shellfish batch remains available to harvest.

The Pacifica Coast option appears in the region picker when the matching
terrain sources and catalog entry are deployed.

### Phase 25 presentation and usage checks

Regenerate the starter scene to see furrows, fences, orchard trees, and
new settlement details. In a built player, verify crop growth, light wind
motion, and the ready marker on both plots and in generated worlds.

**Share optional usage and diagnostics** is off by default, including for
players who opted into the earlier usage-only setting. With consent on, the
client can submit fixed onboarding milestones, return-day milestones,
a frame-rate band from a short focused sample, and a managed-exception
flag. With consent off, telemetry stops and its local milestone and
retention records are cleared. Gameplay and saved progress are unaffected.
