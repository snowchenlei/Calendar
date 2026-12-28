import type { LatestReleaseInfo } from "../types/calendar";

export const REPO_SLUG = "snowchenlei/Calendar";
export const REPO_URL = `https://github.com/${REPO_SLUG}`;
export const FALLBACK_RELEASE_URL = `${REPO_URL}/releases/latest`;
const RELEASE_API = `https://api.github.com/repos/${REPO_SLUG}/releases/latest`;

function formatSize(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes <= 0) return "";
  const mb = bytes / (1024 * 1024);
  return mb >= 1 ? `${mb.toFixed(1)} MB` : `${Math.round(bytes / 1024)} KB`;
}

interface GitHubAsset {
  name?: string;
  browser_download_url?: string;
  size?: number;
}

interface GitHubReleaseResponse {
  tag_name?: string;
  html_url?: string;
  assets?: GitHubAsset[];
}

export async function loadLatestRelease(): Promise<LatestReleaseInfo | null> {
  try {
    const res = await fetch(RELEASE_API, {
      headers: { Accept: "application/vnd.github+json" },
    });
    if (!res.ok) return null;

    const release = (await res.json()) as GitHubReleaseResponse;
    const assets = Array.isArray(release.assets) ? release.assets : [];

    const installerAsset = assets.find((a) => a.name && /Setup.*\.exe$/i.test(a.name));
    const portableAsset = assets.find((a) => a.name && /Portable.*\.zip$/i.test(a.name));

    return {
      tagName: release.tag_name || "",
      htmlUrl: release.html_url || FALLBACK_RELEASE_URL,
      installer:
        installerAsset?.name && installerAsset.browser_download_url
          ? {
              name: installerAsset.name,
              url: installerAsset.browser_download_url,
              sizeText: formatSize(installerAsset.size || 0),
            }
          : null,
      portable:
        portableAsset?.name && portableAsset.browser_download_url
          ? {
              name: portableAsset.name,
              url: portableAsset.browser_download_url,
              sizeText: formatSize(portableAsset.size || 0),
            }
          : null,
    };
  } catch {
    return null;
  }
}
