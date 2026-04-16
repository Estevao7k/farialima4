# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Unity project for a university course (Jogos 2). First-person character controller set in an office environment. Written in C# with comments in Brazilian Portuguese.

## Unity Version & Setup

- Unity 6 project (open via Unity Hub)
- Uses the **legacy Input Manager** (`Input.GetAxis`) for player input, despite the Input System package being installed
- Solution file: `Jogos-2.slnx`
- Single scene: `Assets/Scenes/SampleScene.unity`

## Architecture

All gameplay scripts live directly in `Assets/`:

- **PlayerMovement.cs** — `CharacterController`-based first-person movement (WASD), gravity, and walking animation via `Animator.SetBool("isWalking", ...)`
- **MouseLock.cs** (class `MouseLook`) — First-person camera rotation with cursor lock. Attached to the camera; references the player body `Transform` for horizontal rotation

The player uses `CharacterController` (not Rigidbody physics) for movement. Ground detection uses `controller.isGrounded`.

## Art Assets

- `Assets/MarpaStudio/` — Office environment prefabs, meshes, materials, and textures (third-party asset pack)
- `Assets/genSuit/` — Character model with multiple suit color variants (Beige, Black, Blue, Dark Blue, Striped)

## Language

Code comments and Unity inspector labels are in **Brazilian Portuguese**. Keep this convention when adding or modifying code.
