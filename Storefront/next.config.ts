import type { NextConfig } from "next";

const mediaOrigin = new URL(process.env.NEXT_PUBLIC_MINIO_PUBLIC_URL ?? "http://localhost:9000");
const mediaIsLocal = ["localhost", "127.0.0.1", "::1"].includes(mediaOrigin.hostname);

const nextConfig: NextConfig = {
  transpilePackages: ["pdfjs-dist"],
  turbopack: {
    resolveAlias: {
      canvas: { browser: "" },
    },
  },
  images: {
    dangerouslyAllowLocalIP: mediaIsLocal,
    remotePatterns: [
      {
        protocol: mediaOrigin.protocol === "https:" ? "https" : "http",
        hostname: mediaOrigin.hostname,
        port: mediaOrigin.port,
      },
      { protocol: "http", hostname: "localhost", port: "9000" },
      { protocol: "https", hostname: "*.minio.*" },
    ],
  },
  webpack: (config) => {
    config.resolve.alias.canvas = false;
    return config;
  },
};

export default nextConfig;
