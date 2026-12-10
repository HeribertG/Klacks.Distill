# Automatic reading

Distill reads all enabled accounts (mail, Slack, Telegram, Mastodon and the other sources) by itself, one pass after the other. Automatic reading is on by default: nothing has to be started by hand.

The owner sets it in the settings, or asks the assistant, which proposes the change on a card that the owner confirms (see "assistant actions"). In the settings it is in the card "Read automatically", next to the card "General" in the AI section of the settings page: a switch (on or off) and the interval in minutes. The default is every 15 minutes; the interval can be set from 5 to 1440 minutes (once a day). Both settings are saved as soon as they are changed (the switch at once, the number when the field is left or Enter is pressed). A change applies within about half a minute, without a restart.

The interval counts from the end of the last pass, whoever started it: a pass that the owner started with "Read now" delays the next automatic pass. After a restart the first pass runs at once, unless the switch is off. With the switch off Distill reads only when the owner starts a pass himself.

On the dashboard ("Übersicht") the tile "Abruf" shows a ring: it turns and says "läuft" only while a pass really runs, with since when beside it; otherwise it stands still and says "bereit", with the time of the next automatic pass and the outcome of the last pass beside it ("aus" when automatic reading is off).

Only one pass runs at a time; an automatic pass that falls due while another one runs is skipped and tried again at the next interval. A pass that fails is not a reason to stop: the next one runs at the usual time.

The server configuration can switch automatic reading off for the whole installation (an operator decision, for example for tests); then the switch in the settings has no effect and the settings page says that automatic reading is switched off by the server configuration. The skill get_pipeline_status shows whether automatic reading is effectively on and the interval; "off" is not the normal state.
