# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.1.0] - 2026-12-02

### Added

- `CorsConfig.PreflightMaxAge` (`preflightMaxAge` in configuration): how long a browser may
  cache a policy's preflight response, sent as `Access-Control-Max-Age`. Optional and per
  policy; when omitted the header is not sent, as before.
- First test project (`tests/Cirreum.Cors.Tests.slnx`).

### Changed

- README: documents preflight caching, and that the `default` section is registered as the
  ASP.NET Core default policy and so is not retrievable by its section name.
