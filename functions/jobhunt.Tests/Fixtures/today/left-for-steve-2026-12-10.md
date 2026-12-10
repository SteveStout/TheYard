## heal-server6am-invites-dark-20261209, closed Wed 12/09 08:14 CST

## LEFT FOR STEVE
- Optional: today's 6 AM invites, messages and apply never ran (the fix landed at 08:10). Say "rerun the 6 AM lanes today" and a lane runs them by hand within today's caps. With no word from you, they next run Thu 12/10 06:00.

## sparke011209, closed Wed 12/09 08:50 CST

## LEFT FOR STEVE
Nothing to decide. Spark of Rebellion is Season 1 Episode 1, and The Siege of Lothal is Season 2 Episode 1 because the same order counts it that way. freya's watched mark and resume points are on the right episodes. If the Roku still shows the old list, back out of the show and open it again.

## levelanchor1209, closed Wed 12/09 09:06 CST

## LEFT FOR STEVE
- none

## alertmail1209, closed Wed 12/09 09:32 CST

## LEFT FOR STEVE
- Your call: the RULE 86 items 3 and 4 wording at J:\dispatch\proposed\alertmail1209-rule86-wording.md says "ONE alert email to his own address" where the rule now says "ONE PushNotification to his phone". It is your rule text in a protected file, so no lane edits it. The code already emails either way; nothing waits on this.

## rerun6am1209, closed Wed 12/09 10:18 CST

## LEFT FOR STEVE
- none

## netwatchcopy1209, closed Wed 12/09 11:04 CST

## LEFT FOR STEVE
None.

STOPPED: done

## firetest1209, closed Wed 12/09 11:20 CST

## LEFT FOR STEVE
- none

## replydraft-1a25bc2693d53891, closed Wed 12/09 11:24 CST

## LEFT FOR STEVE
- read the draft and say send, or change it
- Shoaib (imrsoft.com) said to have sent the JD by email; not seen by this lane. default: draft says interested on title, range and type only, no JD claim.

## heal-w6-the-06-00-run-20261209, closed Wed 12/09 11:26 CST

## LEFT FOR STEVE
- None required.

## feeddryrerun1209, closed Wed 12/09 12:02 CST

## LEFT FOR STEVE
None.

## sidedoor1209, closed Wed 12/09 13:32 CST

## LEFT FOR STEVE

- none

## pounce90-19433, closed Wed 12/09 13:38 CST

## LEFT FOR STEVE

- none

## pounce-19433, closed Wed 12/09 13:50 CST

## LEFT FOR STEVE

- none

## playhold1209, closed Wed 12/09 13:52 CST

## LEFT FOR STEVE
1. **The AI copies stall on the TV's Roku. Pick one** (until then, choose the original version on the Roku for a title with an AI copy, as you did at 13:35):
   a. On the Roku, in the Jellyfin app: Settings > Playback > Bitrate Limit, turn on "Enable Limit" and set "Maximum Bitrate" to about 12 (Mbps). The box then transcodes AI copies for the TV instead of sending the file as is. It still looks like 1080p but is re-encoded on the fly. Not yet tried on this box.
   b. Or have a lane re-encode the AI copies with a bitrate ceiling the TV can take: 63 copies, all above their own level's limit. The queue already has a ceiling setting (`max_mbit`). The best first step is a short test clip at 12 and at 15 Mbit/s for you to play on the TV, then the ceiling on new copies, then the 63 old ones. Your word starts it; I queued nothing.
   c. A cheap check that narrows the cause on the TV: plug the TV into Ethernet, or point its Jellyfin app at `http://192.168.50.5:8096` (no TLS, no router loop), and play Leverage S01E01's AI copy again. If it still stalls at 102 s or 472 s, the TV's decoder is the limit and a or b is the fix.
2. **The hold costs upscale time.** You watched about 7 hours today, and the upscale would stand still for most of that. It was not the cause. To let the upscale run while you watch, create the empty file `~/media-work/upscale/UPSCALE_DURING_PLAYBACK`; delete it to bring the hold back. The new code and the bridge (started 13:50 on the switch version) both read it within 15 s.
3. Nothing else needs you. playhold-bridge.service ends on its own once both workers have restarted.

## levcheck1209, closed Wed 12/09 14:02 CST

## LEFT FOR STEVE
None new. The one decision is already on DONE-PLAYHOLD1209.md, item 1 (the Roku bitrate limit or the re-encode ceiling).

## aibitrate1209, closed Wed 12/09 15:46 CST

## LEFT FOR STEVE
1. **Try Leverage S01E01's 1080p AI version again on the TV** (any Season 1 episode, or S02E01). They now run 8 Mbit/s, under the TV's level 4.0 limit, where they used to run 22. Your resume point is kept.
2. Once you're happy with how they look, empty ~/media-work/_to_delete/aibitrate1209/ (the 14 old copies, 104.6 GB). Nothing there is deleted until you say so. The 63.1 GB freed is the library's share; the disk gets it back only when that folder is emptied.
3. Nothing else needs you. r2 does the other 49 copies (about 4 h of card time) as soon as dispatch takes it.

## rebelss3d2place1209, closed Wed 12/09 15:54 CST

## LEFT FOR STEVE
None. Season 3 on the Roku now runs Steps Into Shadow through Legacy of Mandalore in order, and the Season 3 Rebels Recon is under Season 3's extras. If the Roku shows the old list, back out of the show and open it again.

## replydraft-1a25cd109dc95872, closed Wed 12/09 16:04 CST

## LEFT FOR STEVE

- read the draft and say send, or change it
- Ben confirmed the Team lead role and a max of $238,400 but gave no Missouri range ("final offer will factor in Geo"); default: the draft asks the Missouri range question and does not confirm Thursday 12:00 PM Central (the call is his).

## aibitrate1209-r2, closed Wed 12/09 18:08 CST

## LEFT FOR STEVE
1. **Try Star Wars Clone Wars Vol 1 or Vol 2 on the TV** (the 1080p AI version). Both now run 8 Mbit/s, inside the TV's level 4.0 limit, where they used to run 28.
2. Once you're happy with how they look, empty ~/media-work/_to_delete/aibitrate1209/. It holds the 17 old copies (141.4 GB). Nothing there is deleted until you say so. The 87.6 GB freed is the library's share; the disk only gets it back once that folder is emptied.
3. Nothing else needs you. r3 (J:\dispatch\proposed\aibitrate1209-r3.md) continues with the other 47 when dispatch takes it.

## fireflyfix1209, closed Wed 12/09 18:48 CST

## LEFT FOR STEVE
1. **Reinsert Firefly Disc 1** in either drive, when one is free. It will rip only the titles that are not the pilot (about 3 episodes, by content), file them by their subtitles under Firefly Season 1, and leave the pilot (S01E11) alone. A file whose subtitles do not name its episode clearly is held as "Firefly FIREFLYUS_D1 tNN" for the follow-on to place. No other action is needed.
2. **Firefly Disc 3** is still ripping (since 18:16). Leave it in until it ejects. The follow-on checks where it lands.
3. **Spot-check: none required.** All six are sure by name. If you want one look, Ariel (S01E08) had the fewest names (2), but its hospital story leaves no doubt.

## outcomes-20261209, closed Wed 12/09 21:19 CST

## LEFT FOR STEVE
None needed. The Avance line missed the 0.95 gate twice; the Function's next pass will re-offer it.

## leaders-20261210, closed Thu 12/10 04:46 CST

## LEFT FOR STEVE
- none

## fireflyd3check1209, closed Thu 12/10 06:28 CST

## LEFT FOR STEVE
1. **Reinsert Firefly Disc 1** in either drive, when one is free. It rips only the titles that are not the pilot. These should be The Train Job (S01E01), Bushwhacked (S01E02) and Shindig (S01E06), the last three Firefly episodes not in the library. They are filed by their subtitles; anything unclear is held for a lane to place.
2. **Spot-check: none required.** All five Disc 3 files are sure by name. If you want one look, War Stories (S01E09) leaned most on plot words. It is the one with Mal and Wash tortured by Niska.
