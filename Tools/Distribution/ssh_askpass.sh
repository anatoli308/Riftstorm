#!/bin/sh
# Answers ssh's passphrase/password prompt from SSH_PASSWORD (see remote.py).
printf '%s\n' "$SSH_PASSWORD"
