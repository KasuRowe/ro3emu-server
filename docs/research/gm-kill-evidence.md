# GM kill target evidence

- `MG_Common.proto:GmOpEnum.GmKillEntity` is operation 30. `GeneralGMProcReq` carries `gm_type`, `paramString`, and
  `gmListId`; `GeneralGMProcRsp` carries `result` and `errInfo`. The panel uses message 30300 `GENERAL_PROC_GM`.
- `GMConfig[2013]` names `GmKillEntity` in `_kScript`, exposes one target-ID parameter in `_kParameterName`, and
  describes that parameter in `_iDes` as a single unique target ID, with missing/zero meaning the caller itself.
- Decompiled `UI/GM/Controllers/UI_Sys_GMPanelCtrl.lua:_onClickEnter` builds the text from the input widgets and
  `_kParameterField`, then calls `LC_DAL_GM.SendGM`. Its selection substitutions cover `GmShowBuff`, `GmShowAttr`,
  `GmCastSkill`, and `GmTargetCastSkill`; `GmKillEntity` has no such substitution. The displayed target-ID field
  therefore remains an explicit input. `Logic/GM/LC_GMServer.lua` forwards `SendGM` to `GENERAL_PROC_GM`.
- `MG_Player.proto:LockEnemyReq.enemyId`, message 31029, supplies the selected target recorded by
  `CombatService.Lock`. The `!kill` chat shortcut is an emulator test aid (inferred), using that recorded selection.

The implementation supports monster targets and returns explicit nonzero errors for malformed, missing, dead,
invisible, foreign-runtime, player, and self targets. It preserves the panel's zero/self meaning by returning
`FeatureUnavailable` for self instead of selecting a monster implicitly. These eligibility/error choices are
inferred emulator policy. Attribution of ordinary rewards and quest/event kill observers to the GM is also
inferred; the client does not establish the original GM reward policy. The shared combat settlement barrier runs
before corpse/HP publication, so a proven reward rollback restores the living target for retry.

`GmKillTests` uses invented fixture data to exercise panel death publication to another viewer, one-time durable
rewards, chat selection and attack cancellation, admission refusals, and rollback/retry. It does not establish
live-client UI behavior beyond the recovered sender above.
