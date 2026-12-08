# Distill on a company server

A company can run Distill on its own server. Then every person has an instance of their own: their own address (for example anna.distill.company.com), their own login with password and passkey or authenticator app, their own sources, notes and settings, and their own database. Instances never see each other's data. A person with two instances (for example a personal one and, later, a team one) has two logins.

The company's IT runs the server with a command line tool. It creates and removes instances, shows the one-time setup link of a new instance, resets the sign-in of an instance when a person is locked out, makes backups and installs updates. All instances on a server always run the same Distill version; an update stops them for a short time and is switched back automatically for all of them when one instance does not start. Creating or removing an instance can interrupt the other instances for a few seconds.

Every instance runs in the internet mode, also when the server is only reachable inside the company network: signing in always needs the second way (passkey or authenticator app), and the setup needs the setup link from the IT.

AI providers: the IT can store the company's AI key in every instance and lock the AI provider settings. When they are locked, the AI settings show the providers with a note that the IT set them; nobody can add, change, delete or discover providers there. Updating the models of a provider, choosing the default model and switching models on or off still work. Each instance keeps its own daily token budget. Only the IT can lift the lock, on the server.

Speech input and spoken replies use one speech service on the company server that all instances share; recordings are not stored there. When the IT updates or restarts it, speech is unavailable for a moment for everybody.

When a person leaves, the IT removes the instance; a backup is made first, and the company decides who receives it. Distill cannot move notes from one instance into another.
