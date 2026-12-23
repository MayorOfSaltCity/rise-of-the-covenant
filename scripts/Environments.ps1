[Environment]::SetEnvironmentVariable(
    "COVENANT_DIALOGUE_ENDPOINT",
    "http://localhost:11434/v1/chat/completions",
    "User"
)

[Environment]::SetEnvironmentVariable(
    "COVENANT_DIALOGUE_MODEL",
    "qwen2.5:3b",
    "User"
)