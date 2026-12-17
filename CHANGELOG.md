# Change Log

## [1.1.3] - 2022-12-18
- Fixes
  - Fixed spring bone collision correction leaving the bone tail inside a collider after enforcing bone length, when a non-penetrating position is possible.
  - Fixed collision handling stopping after the first collider; all colliders are now processed with bounded rechecks.
  - Added swept-arc collision detection for spring bone tails against collider positions sampled at the current update.

## [1.1.2] - 2022-08-24
- Fixes
  - Fixed a problem in which the names of menu categories were not unified.

## [1.1.1] - 2021-06-01
- Fixes
  - Fixed a bug that an error occurs when the object is not set.

## [1.1.0] - 2021-03-18
- Changes
  - Changed the package name from `izayoi.vgospringbone` to `com.izayoi.vgospringbone`.

## [1.0.0] - 2020-12-01
Initial release.
