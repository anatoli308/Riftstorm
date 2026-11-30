@echo off
rem Answers ssh's passphrase/password prompt from SSH_PASSWORD (see remote.py). Delayed expansion keeps special characters intact.
setlocal EnableDelayedExpansion
echo(!SSH_PASSWORD!
