# The token budget

Distill counts the tokens (input and output) of every model call per day. The owner sets a daily budget in the AI settings. When the budget of the day is used up, Distill makes no further model call that day: new messages wait, and the assistant answers that the budget is used up.

The budget is shared: the mail processing and the assistant spend from the same daily budget. A long conversation with the assistant can therefore leave less for processing mail. A budget of 0 allows no model call at all ("AI off").

The start greeting is one more small model call (about 400 tokens, normally once a day) from the same budget. When the budget is used up or 0, the greeting is a fixed template without a model call.

The assistant can set the daily budget (set_daily_token_limit), also to 0, but only after the owner confirms the card; see "assistant actions". The current value is shown on the card before it changes. In a session signed in with a recovery code (see "recovery way") the budget can only be kept or lowered, in the settings and through the assistant; a raise, switching the AI on again from 0 or undoing a lowering is refused.

The skill get_token_budget shows today's tokens, the budget, what is left and today's web searches. The day is the installation's day.

Web searches that a provider makes are counted per day as well, separately from tokens. The optional web search for more AI providers (at most 3 per day) also spends tokens from the same daily budget; see "provider discovery".

When the budget of the day is used up, Distill reports it once that day to the owner (the bell, and Telegram when the owner set that up; see "owner notifications"). A budget of 0 means the AI is off by the owner's choice and is never reported.
