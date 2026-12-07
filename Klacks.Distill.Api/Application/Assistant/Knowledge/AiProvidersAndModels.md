# AI providers, keys and models

In the AI settings, the card of the providers lists the AI providers Distill can use (OpenAI, Anthropic, Google Gemini, Mistral AI, DeepSeek and Ollama come preset, switched off and without a key). To use one, the owner opens it, enters the API key from the provider's own website and saves.

Saving a key (a new one or a changed one) always switches the provider on, also when it was switched off by hand. Saving without a new key (for example only the name or the address) keeps the switch as the owner set it. The owner can switch a provider off by hand at any time; it stays off until a key is entered again. Adding a new provider with a key also switches it on.

Right after a key was saved, Distill asks that provider for its models and tests its models at once, exactly like the button "Update models" in the card of the models: each new chat model gets one tiny test call ("Reply with ok"), at most 20 per provider and update, and every test counts against the daily token budget. Models that pass are switched on, models that fail are stored switched off. Nothing of the owner's notes or messages is sent. A result window then shows what was found. When the provider refused the key (a wrong or expired key), the window says that the provider refused the key; nothing changes then, and the owner should check the key on the provider's website. Only one model update runs at a time; when one is already running, Distill says so and the owner can press "Update models" later.

Default model: when no default model is set yet, the update makes one of the models it just switched on the default and names it in the result window. For DeepSeek it prefers deepseek-flash; otherwise it takes the first model that passed. Distill never changes a default model the owner chose; the owner can pick another default with the star in the card of the models.

The button "Update models" asks every provider that is switched on. When a provider has a key but is switched off, the result window says so by name (for example "DeepSeek has a key but is switched off"), because Distill does not ask switched-off providers.
