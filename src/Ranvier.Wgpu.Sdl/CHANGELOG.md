---
last_commit_released: 55bd25ea2d7f9b38c4f3c9673072820169076857
depends_on:
  - ../Ranvier.Wgpu/
updaters:
  - regex:
      file: Ranvier.Wgpu.Sdl.fsproj
      pattern: (?<=<Version>)[^<]+(?=</Version>)
  - regex:
      file: README.md
      pattern: (?<=--version ).*
---

# Changelog

This changelog is generated from conventional commits by [EasyBuild.ShipIt](https://github.com/easybuild-org/EasyBuild.ShipIt).

## 0.4.1 - 2026-11-30

### 🐞 Bug Fixes

* *(deps)* Upgrade Ranvier.View to 0.9.0 and WebCore.Sdl to 0.2.8 (#31) ([55bd25e](https://github.com/ranvier-org/Ranvier.Wgpu/commit/55bd25ea2d7f9b38c4f3c9673072820169076857))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/1fdf236a3402b4591868336156123d51248a24c5..55bd25ea2d7f9b38c4f3c9673072820169076857)</small></strong>

## 0.4.0 - 2026-11-30

### 🐞 Bug Fixes

* *(deps)* Upgrade Ranvier.View to 0.8.0 and WebCore.Sdl to 0.2.7 (#30) ([1fdf236](https://github.com/ranvier-org/Ranvier.Wgpu/commit/1fdf236a3402b4591868336156123d51248a24c5))

### ⚡ Performance Improvements

* *(wgpu)* Lift B0 lifecycle/fence/arithmetic guards, deduplicate mesh bindings, and pack browser batches directly (#28) ([918b767](https://github.com/ranvier-org/Ranvier.Wgpu/commit/918b767215c6a65cfd833a9460b28d3885b679e9))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.5.0

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/7164e7ae5993e0c24be26a5e4db297ce08ec37c9..1fdf236a3402b4591868336156123d51248a24c5)</small></strong>

## 0.3.1 - 2026-11-23

### 🐞 Bug Fixes

* *(deps)* Align Ranvier.View.WebCore.Sdl 0.2.3 and Fickl 0.13.0 ([7164e7a](https://github.com/ranvier-org/Ranvier.Wgpu/commit/7164e7ae5993e0c24be26a5e4db297ce08ec37c9))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/78297af07f6b0c7b5bf25845d6247e0546e03166..7164e7ae5993e0c24be26a5e4db297ce08ec37c9)</small></strong>

## 0.3.0 - 2026-11-19

### 🚀 Features

* *(wgpu)* Add multi-pass ViewportRect, backdrop alpha ordering, ExactColor, polyhedra, and pick fixes (#22) ([78297af](https://github.com/ranvier-org/Ranvier.Wgpu/commit/78297af07f6b0c7b5bf25845d6247e0546e03166))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.4.0

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/e947ae9567ba11dabb92446cc6355d8a10431a42..78297af07f6b0c7b5bf25845d6247e0546e03166)</small></strong>

## 0.2.3 - 2026-11-19

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.3.1

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/d5af73cabb4023f0d369b9ace7c69680b1f77e59..e947ae9567ba11dabb92446cc6355d8a10431a42)</small></strong>

## 0.2.2 - 2026-11-18

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.3.0

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/b6db66fe3bb8fc6da0991c3bd003e0579da691d8..d5af73cabb4023f0d369b9ace7c69680b1f77e59)</small></strong>

## 0.2.1 - 2026-11-16

### 🐞 Bug Fixes

* *(deps)* Require FSharp.Core 10.0.100 and build against Ranvier.View.WebCore.Sdl 0.2.0 (#8) ([b6db66f](https://github.com/ranvier-org/Ranvier.Wgpu/commit/b6db66fe3bb8fc6da0991c3bd003e0579da691d8))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.2.1

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/2f9b86b7544e87f8cb7adfd3410bfd4105655587..b6db66fe3bb8fc6da0991c3bd003e0579da691d8)</small></strong>

## 0.2.0 - 2026-11-15

### 🚀 Features

* *(wgpu)* Draw lines and discs under custom WGSL, add user uniforms, shader hooks and WGSL validation (#4) ([a764896](https://github.com/ranvier-org/Ranvier.Wgpu/commit/a7648963dbd93bb009e9853cd296c7b9d2ccd2c4))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.2.0

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/9891fe191cca8716b31691bfc33afe66284fad67..2f9b86b7544e87f8cb7adfd3410bfd4105655587)</small></strong>

## 0.1.0 - 2026-11-14

### 🐞 Bug Fixes

* *(deps)* Build against the stable Ranvier cohort and release stable versions (#1) ([9891fe1](https://github.com/ranvier-org/Ranvier.Wgpu/commit/9891fe191cca8716b31691bfc33afe66284fad67))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.1.0

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/eaa4328e7d956c65460b9bed9e16c04da2aa814d..9891fe191cca8716b31691bfc33afe66284fad67)</small></strong>

## 0.1.0-alpha.2 - 2026-11-13

### 🐞 Bug Fixes

* *(sdl)* Use owned Metal blit queue on macOS and pixel-verify element resize in tests ([eaa4328](https://github.com/ranvier-org/Ranvier.Wgpu/commit/eaa4328e7d956c65460b9bed9e16c04da2aa814d))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.1.0-alpha.2

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Wgpu/compare/de74dbbc0d4bfd5faf079ecc632e193047aea9bb..eaa4328e7d956c65460b9bed9e16c04da2aa814d)</small></strong>

## 0.1.0-alpha.1 - 2026-11-13

### 🚀 Features

* Initial Ranvier.Wgpu and Ranvier.Wgpu.Sdl engine and zero-copy WebCore bridge ([de74dbb](https://github.com/ranvier-org/Ranvier.Wgpu/commit/de74dbbc0d4bfd5faf079ecc632e193047aea9bb))

### 🔗 Dependencies

* `src/Ranvier.Wgpu` updated to 0.1.0-alpha.1
