# Build runners

HEIMDALL uses the Spaz-Industries Windows runner for trusted Windows solution builds and release packaging. Desktop WPF smoke remains hosted because focus/rendering checks require a desktop session.

Trusted Linux CI and Release jobs default to `["self-hosted","Linux","X64"]`: reusable .NET build/test/coverage, layout checks, coverage/CRAP reporting, Linux asset tests, release preflight, inventory, and GitHub publication. One runner executes one job at a time; these jobs queue on a single Ubuntu VM. If it is offline or inaccessible, jobs wait rather than silently spending hosted minutes.

## Configuration

The shared provider is `ScottyMac52/shared-github-workflows`. Both reusable calls and Linux tool setup are pinned to the provider commit containing the new interface. Merge the provider change before the HEIMDALL consumer PR.

Set `LINUX_RUNNER` under **Organization Settings > Secrets and variables > Actions > Variables** to configure organization defaults. Grant variable visibility and runner-group access to HEIMDALL. A repository-level Actions variable with the same name overrides the organization value. Its value is JSON:

```json
["self-hosted","Linux","X64"]
```

Use an additional custom label to select a specific VM if more Linux runners are added. Use `["ubuntu-latest"]` to explicitly select hosted Linux. Runner names are not labels.

The reusable provider also accepts an explicit `linux_runner` input, which overrides its `LINUX_RUNNER` variable. Other provider consumers keep hosted Linux by default until they opt in. Personal repositories can set the repository variable or input, but need their own accessible repository-level runner registration: GitHub does not share an organization runner with a personal repository merely because both call the same shared workflow.

Fork and Dependabot pull requests use hosted Linux, including reruns by maintainers. Windows routing is unchanged.

## Ubuntu VM prerequisites

Use Ubuntu 24.04 x64 with Python 3.12+, Git, curl, tar, build tools, and .NET/Skia native dependencies. For the Ubuntu Desktop image used here:

```bash
sudo apt update
sudo apt install -y git curl tar gzip unzip build-essential python3 python3-venv python3-pip libfontconfig1 libfreetype6 libicu74 libssl3t64 zlib1g libgssapi-krb5-2
```

Register the VM as a Linux x64 organization runner, install its systemd service as the builder user, and permit HEIMDALL in its runner group (including its public-repository policy). The runner service should not run as root.

```bash
uname -m
python3 --version
systemctl --no-pager --type=service --state=running 'actions.runner.*'
```

Shared Linux setup aliases the system Python and prepares a writable .NET directory. It avoids `setup-python`'s non-relocatable hosted Python distributions on the VM. Release preflight and publication can provision missing PowerShell/GitHub CLI in the runner tool cache from official, SHA256-verified release archives without sudo. Existing system versions are reused. No account tokens are saved by this helper.

YAML-only pushes/PRs remain excluded from automatic CI/CD. These workflow changes carry `[skip ci]` while being reviewed. Validate one deliberate run after merging; live execution on this Ubuntu VM has not yet been confirmed.
