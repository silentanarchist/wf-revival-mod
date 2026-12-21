# Changelog

Newest first. Each release page on GitHub carries its own section from this file. Since 0.14.0 one release holds both
builds (Windows `-w`, Android `-a`); a line that applies to one of them only says so. Earlier Windows releases are
listed below; earlier Android ones are in [CHANGELOG-android.md](CHANGELOG-android.md).
Changes made on the server take effect for everyone at once; the ones listed here are those players notice.


## Unreleased

## 0.15.47 - 2026-12-21

### Fixes
- **Opening a deck picker no longer crashes the game.** Since 0.15.45, choosing Classic, Ranked or Skirmish could close the game with a .NET error.
- **Clicking into the mod's console window no longer freezes the game** (Windows). Selecting text in that window used to stop the game until the selection was cleared.

## 0.15.45 - 2026-12-20

### New
- **Chat translation works again:** tap a chat message to translate it into your game's language.
- **Export card art also saves the card icons:** Settings > Mod > Export card art now includes the Energy and armour badges, the rarity gems and every keyword icon, so the Card Creator's card preview can draw them. Export again to get them.

### Fixes
- **Chat messages no longer get lost on a shaky connection.** A message that cannot reach the server is sent again a few times. If it still does not get through, the chat says so, instead of showing it on your screen as if everyone had seen it.
- **Your own chat message no longer shows twice** (it could, for example when it contained a filtered word).

## 0.15.37 - 2026-12-03

### Fixes
- **Android: the mod starts again.** For a short time today the Android build (0.15.35) stopped at every start with "WF Revival could not start properly this time (the mod loader failed to load part of .NET)". Most devices never got it. If yours shows that message, it cannot update itself: put `WFRevival.Android.dll` from this release on the device again, the same way you installed the mod. Windows was not affected.
- **Social > Community shows its news and shared replays again.** The tab stayed blank in games set to English (since 0.15.13).

## 0.15.35 - 2026-12-03

### Fixes
- **Updating on Windows no longer uses a script:** the mod now swaps its own file when it updates, instead of writing and running `apply-update.cmd`. Some antivirus programs (Norton) blocked that script as suspicious, and on some PCs it ran too early, so the update downloaded but never installed and was offered again at every start. The game still closes and opens again by itself after an update.
- **Testers: the tester build is offered reliably:** the check for a tester build is tried up to three times. Before, one failed try made the game say it was up to date, so the tester build was not offered on that start.

### Changed
- **Two builds of the mod:** besides the main build everyone gets, testers now receive a tester build (the main version plus a fourth number, e.g. 0.15.35.1) with changes that are still being tried out. Nothing to set up: the game of an approved tester picks it up by itself, and moves back to the main build when a newer one is out. Tester builds never change how normal matches play.
- **Update log:** the mod's log says what the tester build check found and, when it fails, the full reason.

## 0.15.31 - 2026-11-23

### New
- **One queue for everyone:** every queued match is unranked, so all players search in the same queue. The ranked / unranked switch still shows for now but makes no difference.
- **Friend challenges always use a rule set:** a challenge sent from the game's own buttons now carries its mode's rules (Classic or Skirmish), including the extra warlord health, so both players always play under the same rules.
- **Players online:** the main menu shows how many players are online right now (e.g. "12 Players Online" with a green dot), left of the settings button.
- **Bug reports: "Include extended logs"** (off unless you tick it): sends all the game's and the mod loader's logs and, on PC, Unity's own log and recent crash files, so a crash can be looked at without hunting for files. Only the admins see them.
- **Download progress:** while the mod updates itself, the window shows how much has arrived.

### Fixes
- **Everstorm** (Space Wolves Offence card): its −1 Ranged no longer takes units below 1, as the card says. Restart your game once to get it.
- **Fewer desyncs in friend challenges:** both players now always follow the same rules (Offence card step, starting hand, extra health). Before, each side used its own selected mode.
- **Reconnecting:** a dropped connection gets a steadier 30-second window to come back, up to 9 times per match, and short hiccups no longer count as a drop.
- **Slow connections:** downloads (mod updates, card and text data) keep going as long as data is still arriving, instead of giving up after 2 minutes.
- **"Account not found" when the mod is out of date:** the server now tells you to update the mod (in your language) and your saved sign-in is no longer cleared. If the update can't download, the message says how to update by hand.
- **Old replays still play after a card fix:** a replay recorded before a card change only refuses to play if it contains the changed card.
- **Players with different card data are no longer matched together**, so a game that hasn't restarted since a card update can't desync a match.
- **Deck codes without a warlord** are refused instead of loading a broken deck.
- **Ferren Areios with Vico Therbeus:** with both on the board, Oath troops can use their Oath ability up to 3 times every turn.
- **Bots and Oath:** a bot only uses an Oath ability when it can pay its Energy cost.
- **Report a bug for everyone:** the Report a bug buttons (Settings > Mod, the battle menu, F8) and the offer after a crash follow the server's setting instead of showing to testers only.
- **"Invalid Parameters" at start-up:** a login left over from the original game (email or Google Play) is cleared and the game signs in normally.
- **No "no Defence card" warning** when queuing a mode where the Defence card is picked at the start of the match (Classic).
- **Black menu fix (Android):** still applied on devices that need it, but no longer saves screenshots, and skipped when the loading video is set to Still or Off.
- **Replays:** the move list no longer shows cards from the previous match.
- **Testers deck editor:** backing out returns to the Testers window.
- **Chat:** the typing box ends before the Send button, and the "Type message" hint stays fully visible.
- **Opponent's profile** opens on the first click in a match.
- **The bug report window** no longer lets clicks through to the game.
- **Updating from an old mod:** games with mod 0.14.0 to 0.14.42 can update themselves again.

### Changed
- **Shorter black screen when starting on Android:** 42 start-up tracing hooks were removed, and game methods that several features changed now carry one hook each.
- **Memory in the log:** the log notes the game's memory use around matches and every 5 minutes, and on Android 11+ how recent runs ended, to track down crashes on devices with little memory.

## 0.15.0 - 2026-10-24

The mod is now called **WF Revival**: its file is `WFRevival.dll` (PC) / `WFRevival.Android.dll` (Android). A game with an older mod updates itself and moves the mod to its new name by itself; nothing to do. Android devices with Warpforge Patcher 0.4.0 or older need WF Revival Patcher 0.4.1 installed by hand once (see the Patcher guide).

### New
- **Your language:** the mod's own screens and messages follow the game's language (Settings > General > Language, or the new language button at the bottom right of the sign-in window). Translations come from the server, so they improve without a mod update; most are machine drafts waiting for players who speak the language to check them (help on the translation site). Words the game already has use the game's own translations. Server messages (sign-in problems and the like) come in your language too.
- **Social > Challenge, much improved:** a larger page with its own scrolling friend list and rules list; rules change in place; challenge anyone by **friend code** (type it under the friend list and press Find, even if you are not friends); the Challenge button on a profile, an alliance member or a chat profile opens this page with that player picked.
- **Social > Community (new tab):** replays shared in Discord with `/replay`, each with a Watch button; a box to paste a replay code and watch it; news from the server with a "Join the Discord" button.
- **Skulls in friend matches:** friend challenges hand out the three skulls like the other modes, and cards that trigger on earning a skull work there.
- **Card frames follow rarity:** Common, Rare, Epic and Legendary cards each show their own frame and foil everywhere (hand, board, collection, deck lists). An opponent's hidden card (an Ambush troop, a secret) keeps the plain frame until it is revealed.
- **Hold Tab** (PC) during a match to see the cards left in both decks and both hand sizes.
- **Deck details:** Troop and Stratagem counts under the deck's Energy chart on the Play screen and in the deck editor.
- **Classic Defence card:** in Classic you pick your Defence card at the start of the match (going second), so the deck editor has no Defence slot there any more.
- **Chat:** messages up to 600 characters; alliance chat shows earlier messages straight away.

### Changed
- **Who goes first** is decided by the server in every online match and both games follow it, so the two games can never both start first.
- A draft run uses its own event's deck size ("Skirmish Draft" is named as such).
- Settings > Account: the grey hint text in the boxes is lighter, and the recovery-code message wraps inside the page in every language.
- Social > Friends: request headings sit on rows of their own; the gold line under the buttons matches the alliance page.

### Fixes
- A restarted replay keeps the rules it was recorded with.
- Friend challenges with custom rules no longer let both players start first.

### Behind the scenes
- At the end of each turn the game sends the server a short fingerprint of the board, so when two games ever disagree about a match (a "desync") the exact turn and card can be found and fixed. Nothing private is sent.

## 0.14.0 - 2026-10-17

### New
- **Signed updates:** the mod now installs an update from the server only when it is signed by the project owner, so nobody who got into the server, or between your game and the server, can slip you a different mod. Nothing changes for you: updates arrive as before.
- **Friend requests:** adding someone by friend code now sends them a request, and you are on each other's friend lists once they accept. Social > Friends has two buttons at the top: **Friends** (your list) and **Requests** (requests waiting for you, with accept and decline, and the ones you sent, with cancel; the button shows how many are waiting). Removing a friend takes you off each other's lists.
- **Alliances are back (testing):** Social > Alliances lets you create an alliance (free), find and join open ones, invite players, set roles, and leave; the revival server keeps them. Shown only where the server turns it on. Invite players from their profile or by pasting their friend code next to the member count (Moderator and up); alliance chat opens in the chat window for members only. Trophies and alliance badges are not back yet.
- **Recovery code reminder:** if your linked account has no recovery code, the game's own popup on the main menu asks you to make one. **Set it up** opens Settings > Account; **Not now** asks again 3 days later. Until a code exists it asks once each time the game starts, never during a match.
- **Report a player:** in your Profile's battle log, **REPORT** (next to the opponent's name) on a match against another player opens a short form: why (cheating, unsportsmanlike, stalling / AFK, other), what happened, and whether to send your recent game log. The admins review the match from both players' recordings and the server's own record of it.
- **Anti-cheat (report only):** during online matches the game's own built-in detectors are switched on: one notices the game's memory being edited (mana, health and the like), the other the game being sped up. They block nothing; an alarm only goes to the admins as a report.
- **Settings > Account: recovery code.** Once linked, a password box and **Create recovery code** sit under Open profile and Sign out. The code is saved to a file (Downloads, or the mod's UserData folder if the game cannot write there) and shown hidden, with **Show** and **Copy** buttons, so it stays safe on stream. It is the same code the website's Profile page makes; making one cancels the old one.
- **Replay codes:** in your Profile's battle log, **CODE** next to a match copies a short code for its replay (like K7M2-QX9P) to share on Discord or anywhere. To watch one, copy the code and press **Watch a replay code** in **Settings > Mod**. The CODE button (left of your own name) says COPIED when the code is on your clipboard. A code keeps working after the match leaves your battle log; see and remove your codes on the website's Profile page.
- **Friend challenges:** a new rule, **Unspent mana carried over (at most)** (0 to 5). It starts at the chosen mode's value (Skirmish: 1, as in its original rules), and replays keep it; replays saved before this play back without any carried over, as they were played. Both players need this version.
- **Friend challenges:** the - and + buttons are hidden when they would not change a value (at its lowest or highest).
- **Settings > Mod > Compress Card Art:** a tick box under Export card art, on by default (the art is saved at 512 x 512, as before). Untick it to save the art at the game's own size (1024 x 1024) for the best quality; this takes much longer, and slower devices may need 5 minutes or longer.

### Changed
- **Social > Challenge is a tab of its own:** it opens straight away like the game's other tabs, instead of the Alliances tab being swapped for it after the click; picking a friend, a mode or a rule updates the page at once. The game's Alliances tab is kept for when alliances return (hidden until then).
- **Testers button and Testers window:** the Testers button on the menu bar now appears with the rest of the bar, picture included, and the Testers window's PLAY tab opens straight away like the other tabs, instead of being swapped in after a moment.
- **Settings and Profile:** Settings > Mod and Settings > Account appear already finished instead of changing a moment after they open; the battle log's CODE and REPORT buttons are in place as each row appears and stay put while scrolling; your own Record on the Profile page is ready when you open it.
- **Menu ribbons drawn once:** the Social window's CHALLENGE tab and the Testers window's PLAY / DECKS / CARDS tabs are now set up as each window is built, before it appears, instead of being changed after it opens; the buttons no longer change in front of you.
- **Android only:** the game no longer asks for permission to send phone notifications, and no longer shows its own "Please enable notifications" popup (a revival server never sends any).
- **More robust start-up:** the mod's changes to the game are applied one at a time, so if one cannot be applied (for example after a game update) only that one is left out and everything else still works.
- **Settings > Account:** once linked, the "Linked to ..." line and the buttons sit right under the username box, with a new **Open profile on website** button (left) beside Sign out (right), which opens your profile page on the website. The page no longer shows "Could not reach the server" when a re-check of the link fails while the link is known.
- **Error popups** that told you to contact the game's old publisher (support@everguild.com) now give the revival's address, wf-revival@silentanarchist.com.
- **Server name:** the mod now connects to **wf-revival.silentanarchist.com**, and the website moves there too. If your settings still name warpforge.silentanarchist.com, the mod switches them over by itself; while the new name is not reachable yet, the old one (the same server) is used. The old name keeps working for now and will be retired in a later update.

### Fixes
- **Log:** the line "scene changes cannot be followed: Method unstripping failed" no longer repeats over and over in the game's log.
- **Notification counts:** the red count circle no longer shows on the Testers button and Social's Challenge tab (they showed Social's and the alliance invitations' counts).
- **Match connection after a server restart:** a game left open while the server restarted was turned away by the match service every 2 seconds for up to 20 minutes (its match ticket was no longer known). The mod now gets a new ticket as soon as one is refused.
- **Turn timer:** the timer length is taken from the server once per match, so the two players can no longer end up with different timers if the server setting changes mid-match.
- **Smoother menus:** the Social page and the collection no longer search the whole scene over and over in the background.
- **Challenges:** with a friend's custom-rules challenge still waiting, an ordinary challenge you sent to someone else could take those rules on your side only, so the two games disagreed.
- **Shorter logs:** the game's "No listener registered to this event" line (about 70% of a PC log) is left out, and old investigation tools were removed (freeze trace, deck and AI diagnostics). Diagnostic logging stays on.
- **"While in play" on enchantments:** an enchantment's "while in play" ability was applied once and never refreshed, so Space Wolves' Everstorm (all units -1 Ranged) only ever affected the two warlords. It now reaches units played later too; a jammed unit still loses its effects.
- **The AI's deck fits the mode:** the AI could play any of the game's prebuilt decks, whatever the mode (a server setting kept from the original game switched off the game's own bot-list check), so a 12-card Skirmish deck could face a 30-card Classic AI. The check is back on, and the AI's deck now follows the mode's deck size: Classic and Classic Draft get Classic bot decks, Skirmish gets Skirmish ones, and modes with no bot deck of their size (60-card Custom Test) get a Classic one.
- **Friend challenges:** a Custom Test deck can no longer end up in a Classic challenge. Choosing a deck on the Custom Test page also set it as your Classic deck, so a challenge could start with a 60-card deck. Now the challenge stops with a message asking you to pick a Classic deck first.
- **Deck editor > Deck info:** the Troops and Stratagems lines show how many of each the deck has again (they showed only the words).


## 0.13.26-w - 2026-10-14

### New
- **Offence cards per game mode:** each game mode has its own Offence card switch, set by the server owner on the website's Server page. All current modes have it on; a new mode starts with it off. Replays remember whether the match had the pick.
- **Friend challenges (Social > Challenge):** two more rules. **Offence cards** on or off (starts at the chosen mode's setting), and **Goes first**: Random (the game decides as usual), You, or Opponent. The friend sees both in the challenge popup. Both players need this version: a challenge from an older mod can't be accepted, and the other way round. Not yet confirmed in play.
- **Settings > Mod > Export card art (needed for the website):** saves the card pictures and card text from your own copy of the game into one zip, `UserData/WarpforgeRevival/card-art-export.zip` in the game's folder (on PC the folder opens when it is done). It holds every card's art at 512 x 512, the pop-out masks of troops and warlords, the faction frames, and every card's name, rules text and lore in all of the game's languages. The button shows the progress; it takes a minute or two. Load the zip on the website's Profile page: the website no longer serves official card art or text itself, so the Card viewer, Examples and the card creator show official cards (in the language chosen there) only from your export.
- **Bug reports (testers):** press **F8** (PC), **Settings > Mod > Report a bug**, or in a match **Report bug** in the gear menu (next to Resign). The game takes a screenshot, asks for a title, the type of problem, how bad it is and what happened, and sends it with the game's recent log and details of your device and what you were doing. You get a number (B-0042) and the report on the website's new **Bugs** page.
- **Crash and freeze reports (testers):** if the game crashes, freezes, or is closed while frozen, the next start offers to send a report with what was saved at the time. On PC a frozen game also shows a short message after 30 seconds. Reports that can't be sent are kept and sent at the next start. Known issue: the offer sometimes pops up even though the game did not crash (mostly on Android); it can be ignored. It should no longer appear after the game was put in the background (phone screen off, home button, another app) and then closed or ended by the phone, after it was swiped away or closed from the taskbar, or after an update replaced the mod or the game, but this still needs testing.

### Changed
- **Card versions:** the old card pack is no longer downloaded (nothing used its cards). Replays record the server's card bundle version instead, the same on PC and Android, so a replay only plays with the cards it was recorded with; replays recorded before still play.
- **Sign-in window:** the first box is now called **Username**, the same as on the website (it said Name), and the server's messages there say username too.
- **Android: Settings > General > Quit** now closes the game completely (it also leaves the recent apps), the same way the game closes after an update. Before, it could leave the game half-open.
- **Settings > Mod:** the website button is now called **Open** and opens the website's home page (it opened the Card Creator).

### Fixes
- **Social > Challenge:** Classic's starting hand in the challenge menu now starts at the game's own 3 cards (+1 for the second player) instead of 4.
- **Mulligan:** the mulligan closes before the Offence / Defence card step. After Continue, the mulligan cards no longer stay on screen under the pick, nor in front of the opponent's Offence card when it is shown to the player going second; they appear in your hand afterwards.
- **Draft:** after picking a pack, the next packs appear once the server has answered, instead of the packs you just chose from coming back for a moment (and refusing a tap). Should fix it on slower connections, phones especially; not yet confirmed in play.
- **Draft:** when a Draft search ends against the AI, the AI now plays a deck that fits the Draft's rules: a Classic deck in Classic Draft (it was given a Skirmish bot deck), and in a Draft with other deck rules the bot deck nearest its deck size. Confirmed in Classic Draft; other Draft rules not yet confirmed in play.
- **Chat > Report message** now reaches the server admins (the report went only to the game's old analytics service). Not yet confirmed in play.


## 0.13.2-w - 2026-10-11

### New
- **Sign-in window, creating an account:** **Create account** now opens its own page in the window instead of making the account straight away. It asks for:
  - the name;
  - the password, and the password again to confirm it;
  - a tick box: "I am 16 or older and agree to the Terms and Privacy notice", with a **Read** button that opens them.

  **Create account** only works once the box is ticked and both passwords match. **Back** returns to signing in.
- **Sign-in window, Terms and Privacy notice:** when the server's notice changes, the next sign-in with a password shows the same tick box before letting you in.
- **Settings > Mod:** the Website tab is now called Mod. It shows the mod's version and has a **Check for updates** button under the Card Creator link: if the server has a newer mod, it downloads it and restarts the game (on Android, closes it; open it again).

## 0.13.0-w - 2026-10-11

### New
- **Social > Challenge:** challenge a friend with your own rules. Pick a mode (Classic or Skirmish) as the starting point, then set warlord health (x1.0 to x3.0) and health change, starting hand, extra cards for the second player, cards drawn per turn, hand limit, starting mana, mana per turn, overtime turn and turn timer. The menu also lists the mode's deck rules. Your friend sees the rules on the challenge popup, and both games play by them.
- **Replays keep their rules:** each new replay saves the rules it was played under, including a challenge's custom rules, and plays back under them. Changing a mode's rules no longer breaks old replays. A replay from a different card set or mod rules version is refused, with the reason shown. Replays saved before this play as before (not yet confirmed in play).

### Changed
- **Custom Test warlord health:** the multiplier applies to the warlord's own health first, then any health change is added.

### Fixes
- **Testers button:** shows up even when the server could not be reached while the game was loading; the mod asks again a few times.

## 0.12.34-w - 2026-10-10

### New
- **Testers window** (testers only): the Testers button in the menu bar opens a window laid out like Collection, with its own ribbon. **Play** shows the tester-only modes as Play-screen tiles (for now Custom Test, at full height). **Decks** goes straight to the Custom Test deck list; Back closes the window. **Cards** is the card list; for now Space Wolves are left out on purpose, to check it is separate from the normal Collection. While the window is open, the Testers button is lit in the menu bar, not Collection.

### Changed
- **Custom Test** is no longer on the Play screen or in Collection > Decks. It is for testers only, through Testers > Play and Testers > Decks.
- **Collection > Decks:** Classic and Skirmish are both full-size tiles again (not yet confirmed).
- **Play screen:** Skirmish and Practice share the first column, one above the other, followed by Classic, then Draft, now called **Classic Draft**.
- **Testers button** has its own picture (a servo-tool medallion) and no longer shows Social's helmets first.
- **Classic Draft:** the three warlords offered are always from three different armies (a server change, already live for everyone).

### Fixes
- **"Data update rate exceeded" and "Error connecting to server" popups** (mostly on the draft screen): the mod keeps fewer connections open to the server and tries a request once more when its connection fails or the server is too busy to take it, so these popups should show up far less often (not yet confirmed).

## 0.12.20-w - 2026-10-09

Changes since 0.12.3 (the first release with a changelog).

### New
- **Match replays.** Matches you play are recorded on the server, and Replay in the battle log plays them back, including other players' matches. The replay moves past the mulligan screen by itself.
- **Friend challenges (direct connect)** work again, between PC and phone too. For now a challenge can only be a Classic or Skirmish match.
- **Friends list** shows who is online or in a match, once you have added each other.
- **Profile:** the Warlord Mastery box is back (your warlord with the most wins).
- **Draft:** the server chooses the packs offered each round. The draft screen has its title, help text and picture again.
- **Testers button** in the main menu bar, shown only to in-game testers. Nothing behind it yet.

### Fixes
- **Draft:** tapping a pack twice quickly should no longer add it to your deck twice, and a pack you just picked should no longer be offered again straight away (not yet confirmed in play).
- **Draft:** the Free entry button is now centred under the screen's text.
- **Retries:** the server no longer carries out a request twice when the mod resends it after a dropped connection.
- **Support:** the Website button no longer opens the site twice.
- **Updates:** the "Mod updated" message now stays on screen for its whole countdown, and the "Close now" button that froze the game is removed.
- **Logging:** the log now notes screen events (focus lost or regained, no frames drawn for a while) to help track down black or frozen screens.

### Windows only
- Nothing beyond the changes above.
