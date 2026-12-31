# Google Play testing checklist

## Decide before the first upload
- [x] **App ID:** staying with `com.hellfall.game`. It can never change after the first upload.
- [x] **Announcer voice:** the three voice lines were removed from the game, because their free plan does not allow commercial use.
- [ ] **Name:** check that "Hell Fall" is free to use on Google Play and as a trademark.

## Make the upload key (once)
1. In Unity, open Edit > Project Settings > Player > Android tab > Publishing Settings > Keystore Manager.
2. Choose Keystore > Create New > Anywhere, and save it **outside this project folder**, so it never reaches GitHub.
3. Set the passwords, name the key `upload`, set validity to 50 years, then Add Key and accept using it for this project.
4. Back up the key file and passwords in two safe places.

Unity forgets the passwords each time it closes. Type them again in Publishing Settings before a release build.

## Build
Menu: **Hell Fall > Build Google Play Bundle**. The file goes to `Builds/GooglePlay/`. The version code goes up by one when a bundle with the current code is already there. Google Play refuses a code it has already received, so keep the old bundles.

## Play Console
1. Create the app: Game, Free, English. An app that has been offered for free cannot become paid later.
2. Store listing: text from `listing.md`, plus `icon_512.png`, `feature_graphic.png` and `screenshots/`.
3. Privacy policy: put `privacy-policy.md` on a public web page (not a PDF), and enter the link.
4. App content answers for this version:
   - **App access:** everything is available without signing in.
   - **Ads:** no. Change this when ads are added.
   - **Advertising ID:** not used. The build removes its permission.
   - **Data safety:** data is collected, because of Google Analytics for Firebase. Check each answer against Google's page before you submit: https://support.google.com/analytics/answer/11582702
     - Collected: app interactions, device or other IDs, approximate location (from the IP address). Purpose: analytics.
     - Encrypted in transit: yes. Collection is not optional for the player.
     - Shared: no, as long as Google only processes the data for you.
   - **Content rating:** game; cartoon or fantasy violence, yes; no realistic blood, gambling, user chat, purchases or location sharing. Mention the hell, demon and skull theme if asked about frightening content or language.
   - **Target age:** 13 and over. Choosing younger ages brings in the Families policy.
   - **News, government, finance, health:** no.
5. **Internal test first:** upload the bundle, add your own email, and install from the test link. It is ready within minutes.
6. **Closed test next:** promote the same build. Personal accounts created after 13 November 2023 need at least 12 testers opted in for 14 days in a row before applying for production. Invite 15 to 20 so a few can drop out.
7. **Countries:** in both the closed test and production, leave out these 31. Analytics starts when the game opens, and there is no consent prompt yet. Add the prompt before releasing in any of them.
   - **EU (27):** Austria, Belgium, Bulgaria, Croatia, Cyprus, Czechia, Denmark, Estonia, Finland, France, Germany, Greece, Hungary, Ireland, Italy, Latvia, Lithuania, Luxembourg, Malta, Netherlands, Poland, Portugal, Romania, Slovakia, Slovenia, Spain, Sweden.
   - **Rest of the EEA (3):** Iceland, Liechtenstein, Norway.
   - **United Kingdom.**
   - Do not turn on the option that adds new countries automatically, if Play Console offers it.

## Tell testers
- Uninstall any APK you sent them before. The Google Play version is signed differently and cannot install over it, so progress from the APK is lost.
- Anyone in the internal test must leave it before joining the closed test.
