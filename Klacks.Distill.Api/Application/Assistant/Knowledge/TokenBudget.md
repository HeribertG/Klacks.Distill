# The token budget

Distill counts the tokens (input and output) of every model call per day. The owner sets a daily budget in the AI settings. When the budget of the day is used up, Distill makes no further model call that day: new messages wait, and the assistant answers that the budget is used up.

The budget is shared: the mail processing and the assistant spend from the same daily budget. A long conversation with the assistant can therefore leave less for processing mail. A budget of 0 allows no model call at all.

The skill get_token_budget shows today's tokens, the budget, what is left and today's web searches. The day is the installation's day.

Web searches that a provider makes are counted per day as well, separately from tokens.
