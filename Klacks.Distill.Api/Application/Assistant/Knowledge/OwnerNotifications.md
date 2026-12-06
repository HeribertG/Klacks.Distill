# Notifications to the owner

Distill tells the owner about four urgent situations, and only about these (security alerts at sign-in are a topic of their own, security_alerts):
- a note with a deadline today or tomorrow (once per note);
- an account that needs a new sign-in (also when the stored mailbox password was rejected or can no longer be read);
- the daily token budget is used up (once a day; a budget of 0 means the owner switched the AI off and is never reported);
- fetching has been failing for hours: a pass must fail for at least 3 hours, or for twice the reading interval when that is longer (for a linked device, such as WhatsApp or Signal, 3 hours). Short outages, rate limits and time-limit codes are ignored. The state of the last pass is kept in memory, so after a restart a failing pass is counted from the next failed pass.

Where: the bell in the header always shows them, with a count and a link to the page; it turns red when the Telegram channel has a problem. Telegram is optional and only when the owner set it up.

The Telegram channel is a separate bot the owner creates at BotFather and enters in Distill's settings; it has nothing to do with the Telegram reading account. The recipient is only the owner's own chat and only the owner sets it. The token is stored encrypted and is never shown again.

Setting up the Telegram bot (Settings, card "Notifications"):
1. In Telegram, send /newbot to BotFather and create a bot just for Distill; BotFather answers with its token.
2. Paste the token into the Bot token field of the card and save it with the icon next to it. Distill then shows the bot's name. A new token ends the connection to the chat.
3. Click "Connect to Telegram": Distill shows a link with a one-time code (valid about 10 minutes). Open it in Telegram and tap Start.
4. Distill shows the time and the last four digits of the chat that wrote. If that was the owner, confirm "Yes, this is my chat"; otherwise cancel and connect again. Only after the confirmation is the chat stored.
5. Switch on "Notify over Telegram" and send a test message.

The bot token is a secret: it goes only into the Bot token field of the settings, never into the chat with the assistant (what is written in the chat goes to the AI provider). If a token was pasted into the chat anyway, the owner should replace it at BotFather (/revoke) and enter the new one in the settings.

The messages are written in the owner's profile language; there is no separate language choice for them. When the owner changes the profile language, the notifications follow.

Rules of delivery:
- quiet hours 22:00-07:00 in the installation's time zone (Distill:TimeZoneId); what happens at night comes as one message at 07:00;
- at most one message every 2 hours; what arrives meanwhile waits and comes together;
- each situation is reported once until it is resolved, and again if it comes back;
- the message holds fixed lines, counts and a link to Distill only; it never names a sender, a subject, an account, a note or mail text or any AI text;
- in the internet mode the link always goes to the public address of the server and cannot be changed in the card; in the local mode the owner sets it;
- the link works only where the owner can reach Distill; Distill listens on this computer only unless the owner made it reachable;
- a message whose delivery is unclear is not sent a second time;
- a revoked token stops the sending: the owner needs a new token and a new pairing. A blocked bot or a deleted chat stops it too: the owner pairs again. The bell and the settings show it;
- the owner can send a test message from the settings (not in the assistant), at most once a minute; it ignores the quiet hours.

The assistant can list and explain these notifications (list_owner_notifications: kinds, counts, whether the channel works, whether it is quiet now, when the next message may go). It cannot send them, and it cannot send any message; it cannot set up, change or switch off the channel.
