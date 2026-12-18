# Google Play Console — Si Pitung: Legends of Batavia (Android v1.3.2, versionCode 10302)

> Created by Ariana Mischa Fadhila from Syubadubin Studios.
> This file collects every answer and asset the Play Console asks for, in the order the Console asks for them.

## 0. Build the release

```powershell
./installer/android/build-android.ps1            # -> dist/android/v1.3.2/*.aab + *.apk + SHA256SUMS-android.txt
./installer/android/build-android.ps1 -Deploy    # also installs on a USB device (auto-approves install prompts)
```

| Artifact | Use |
| :--- | :--- |
| `SiPitung-v1.3.2-android-playstore.aab` | **Upload to Play Console** (Production / Testing track) |
| `SiPitung-v1.3.2-android-arm64.apk` | Sideload / QA devices / GitHub Releases |

The first run creates the **upload key** at `installer/android/keystore/` (`sipitung-upload.keystore` + `signing.props`, both git-ignored).
**Back up both files right away** (password manager or encrypted storage). If you lose them, Google has to reset the upload key, which can take days.
Enable **Play App Signing** (the default for new apps): Google keeps the app signing key, and you keep only the upload key.

Technical facts the Console checks:

| Requirement | Value |
| :--- | :--- |
| Package name | `com.syubadubin.sipitung` (permanent, cannot change) |
| targetSdk / minSdk | 36 / 24 |
| ABI | arm64-v8a (64-bit only, meets the 64-bit requirement) |
| 16 KB page size | `libraylib.so` linked with `max-page-size=16384`, APK verified with `zipalign -c -P 16` |
| OpenGL ES | 3.0 required (`<uses-feature android:glEsVersion="0x00030000">`) |
| Orientation | Landscape (sensorLandscape) |

## 1. Create app

- App name: **Si Pitung: Legends of Batavia**
- Default language: **Indonesian – id** (en-US is added as a translation), or the other way round. Both listings are ready.
- App or game: **Game** · Free or paid: **Free**

## 2. Store listing (Grow → Store presence → Main store listing)

Everything is under `fastlane/metadata/android/<locale>/` (also usable with `fastlane supply`):

| Field | File | Limit |
| :--- | :--- | :--- |
| App name | `title.txt` | 30 |
| Short description | `short_description.txt` | 80 |
| Full description | `full_description.txt` | 4000 |
| App icon 512×512 | `images/icon.png` (also `store/playstore/graphics/icon_512.png`) | 1 MB, 32-bit PNG |
| Feature graphic 1024×500 | `images/featureGraphic.png` | 15 MB |
| Phone screenshots | `images/phoneScreenshots/*.jpg` (8 × 1920×1080) | 2–8 |
| 7-inch tablet | `images/sevenInchScreenshots/*.jpg` (8 × 1920×1200) | up to 8 |
| 10-inch tablet | `images/tenInchScreenshots/*.jpg` (8 × 1920×1200) | up to 8 |
| Release notes | `changelogs/10302.txt` | 500 |

Screenshots are real captures from a Huawei MatePad (Mali-G51) running the release build: `store/playstore/screenshots/raw/`.
To regenerate them, run `python installer/android/make_store_screenshots.py`.

Other listing fields:
- **App category:** Game → **Action**
- **Tags (suggested):** Action, Shooter, First-person shooter, Arena, Fantasy, Offline
- **Contact email:** a public support address you control (required; it appears on the listing). Do not use a personal address.
- **Website:** `https://github.com/SyubadubinStudios/SiPitung`
- **Privacy policy URL:** host `store/playstore/privacy-policy/index.html`, for example on GitHub Pages:
  `https://syubadubinstudios.github.io/SiPitung/privacy-policy/`. Then replace `support@syubadubin.example` in that file with the real support address.

## 3. App content (Policy → App content)

### Privacy policy
The URL above.

### Ads
**No, my app does not contain ads.**

### App access
**All functionality is available without special access.** There is no login.

### Content rating (IARC questionnaire)
Category: **Game**. Suggested answers:

| Question | Answer |
| :--- | :--- |
| Violence | **Yes.** Fantasy violence against non-human supernatural creatures (demons, spirits) with ranged and melee weapons. Blood is stylized: no realistic gore and no dismemberment of humans. "Glory Kill" finishing moves are stylized slow-motion strikes on monsters. |
| Violence against humans / realistic humans | **No.** Enemies are mythological creatures. |
| Fear / horror themes | **Yes, mild.** Folklore ghosts (Kuntilanak, Pocong, Genderuwo) in a fantasy setting. |
| Sexual content / nudity | No |
| Language (profanity) | No |
| Controlled substances | No ("Jamu" is a traditional herbal health pickup, not a drug) |
| Gambling / simulated gambling | No |
| User interaction / chat | No |
| Shares location | No |
| Digital purchases | No |

Expected result: around **PEGI 12 / ESRB Teen / USK 12 / IARC 12+**, depending on how the violence questions are worded.

### Target audience and content
- Target age groups: **13–15, 16–17, 18+** (do **not** select under-13 groups)
- Appeals to children: **No**

### News app
No.

### Data safety

| Section | Answer |
| :--- | :--- |
| Does your app collect or share any required user data types? | **No** |
| Is all user data encrypted in transit? | Not applicable (nothing is transmitted). If the form insists, answer **No data collected** |
| Do you provide a way for users to request data deletion? | Data stays only on the device; uninstalling or clearing storage deletes it |

Why "No" is accurate:
- Save data (LiteDB) and logs (Serilog, 7-day rolling) stay in the app's private storage and are never uploaded.
- There is no analytics, ads, crash-reporting SDK or account system.
- The `INTERNET` permission serves only the optional co-op mode against a self-hosted local server (`localhost:5077`). Google's definition of "collection" excludes data that only goes to servers the user controls.

### Government apps / Financial features / Health
Not applicable.

## 4. Release

1. **Testing → Internal testing → Create release** → upload the `.aab` and paste `changelogs/10302.txt` for each language.
2. Add testers (an email list) and install through the opt-in link. Check that touch controls, audio and saving work.
3. New personal developer accounts must run a **closed test with at least 12 testers for 14 days** before Production access is granted.
4. **Production → Create release** → promote the tested release → choose countries (suggested: Indonesia first, then worldwide).
5. Review usually takes 1–7 days for new apps.

## 5. Pre-launch checklist

- [ ] `build-android.ps1` completes; the `.aab` and `.apk` are in `dist/android/v1.3.2/`
- [ ] Keystore and `signing.props` are backed up outside the repository
- [ ] The release APK has been played on a real device: boot, menu, arena, touch controls, pause/resume, language switch
- [ ] The privacy policy is hosted and its URL opens in a browser
- [ ] The support email in the privacy policy and in the Console is a real public address
- [ ] Store listing text is pasted for **id** and **en-US**
- [ ] Icon, feature graphic and screenshots are uploaded for both languages
- [ ] Content rating, Data safety, Ads, App access and Target audience are completed
- [ ] Internal test release is uploaded and checked on at least one phone and one tablet

## 6. Known limitations (v1.3.2 Android)

- **arm64-v8a only.** Older 32-bit-only devices are excluded, which is acceptable for a 3D FPS. To add armeabi-v7a or x86_64, build raylib for that ABI (`build-raylib-android.ps1`) and add the RID.
- **Performance:** about 30–36 FPS on a Mali-G51 tablet at the logical 1280×800 render resolution. Faster GPUs reach the 60 FPS cap.
- **Co-op Horde** needs a self-hosted SignalR server and is not advertised on the store listing.
- **Debug builds** of the Android project can deadlock at start-up, because the game loop runs on raylib's native thread under the Mono debugger. Always test **Release** builds; `build-android.ps1` does this.
