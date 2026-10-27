# Who has GM (`Ro3Emu:GmAccounts`)

GM commands are the `!` lines in chat (`!help`), the client's GM panel (30300) and the GM transmit/inspect messages
(1031/1034). One check decides all of them: `GmCommands.Allowed`.

| `GmAccounts` | `GmOpenWhenEmpty` | in game |
|---|---|---|
| listed accounts | any | only those accounts, spelled as stored (an account name is one account in any letter case; the list matches its stored spelling) |
| empty | unset, host not started as Production | everyone (tests, `tools/run-server.ps1`, local play) |
| empty | unset, host started as **Production** | **nobody** |
| empty | `true` / `false` | everyone / nobody (an explicit value wins over the environment) |

"Started as Production" means the environment was set explicitly: `ASPNETCORE_ENVIRONMENT=Production`,
`DOTNET_ENVIRONMENT=Production` or `--environment Production`. ASP.NET's own default when nothing is set is also
called Production, but it does not count, so tests and local runs keep "empty = everyone".

At startup the server logs who has GM. With an empty list it warns loudly in both cases that matter:

- Production and nobody has GM: `!!! Production: Ro3Emu:GmAccounts is empty, so NO account has GM commands in game.`
- GM open to everyone on a public address (`PublicHost` not loopback): `!!! Ro3Emu:GmAccounts is empty and GM is open: EVERY account can use GM commands in game ...`

## Browse items

In **Common → Add item**, the client hook shows an item grid with ten rows per page. Search by item name or ID,
filter by type or quality, and use **Previous / Next** to browse. Select a row, enter a positive quantity, then click
**Add selected item**. The server reports the result through the usual GM notice. Changing a filter or page clears
the selection. **Back to commands** returns to the original ID inputs and presets.

The catalogue is read from your installed client and uses its item names plus the installed English translations.
After updating the hook, restart the game through `scripts\start.cmd` to install it. The browser uses the same GM
request and account permissions as the original panel; see [client evidence](../research/gm-item-browser-evidence.md).

## Kill a monster

Select a living monster, then type `!kill` in chat. This local test aid uses the client's locked target (31029).
`!kill <UID>` also accepts an explicit unique entity ID. The GM panel's **Gameplay → Kill target unit** button works
with that same UID entered in **Target ID**, followed by **Execute**. Use the spawned unit's UID, not its NPCConfig
template ID. The panel does not automatically substitute your selection for this operation.

Only living, visible monsters in the GM's current scene/line/instance are accepted. Player and self kills are
unsupported. The client's `0` default means self, so the panel refuses it with an explanation; it does not mean
the selected monster. Kills use the ordinary durable reward/death flow, including kill observers and corpse removal.
Reward attribution to the GM is inferred; see [GM kill evidence](../research/gm-kill-evidence.md).

## Configuration

Like every `Ro3Emu:` option, the list can be set in `appsettings.json`:

```json
{
  "Ro3Emu": {
    "GmAccounts": [ "your-admin-login" ]
  }
}
```

or through environment variables, one per account: `Ro3Emu__GmAccounts__0=your-admin-login`,
`Ro3Emu__GmAccounts__1=another-login`, and so on. The value is the game login (account name), not a character name.

## The loopback tool

`POST http://127.0.0.1:5380/ro3emu/gm?account=<account>` (body `!warp 10111 150 190`) answers only on loopback and
keeps its own rule: with an empty list it runs for any online account, with a list only for listed accounts.
Production does not close it; it is the operator's tool on the server machine.

## A public server

On a server that other people can reach, start the host as Production and list the GM accounts. With systemd, a
drop-in such as `/etc/systemd/system/ro3emu.service.d/gm.conf` (adjust the unit name to yours) needs both lines:

```ini
[Service]
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=Ro3Emu__GmAccounts__0=your-admin-login
```

More GMs: `Ro3Emu__GmAccounts__1=...`. Passwords never go in the unit, the repository or these docs. After
`systemctl daemon-reload` and a restart, the log shows `GM accounts: your-admin-login`.
