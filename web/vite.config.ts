import { copyFileSync, existsSync, mkdirSync, readFileSync } from "node:fs";
import path from "node:path";
import { defineConfig, type Plugin } from "vite";
import vue from "@vitejs/plugin-vue";

const CONFIG_FILES = [
  "holiday.json",
  "workday.json",
  "solarHoliday.json",
  "lunarHoliday.json",
  "weekHoliday.json",
];

function sharedConfigPlugin(): Plugin {
  const sharedConfigDir = path.resolve(__dirname, "../aspnet-core/Config");

  return {
    name: "snow-calendar-shared-config",
    configureServer(server) {
      server.middlewares.use((req, res, next) => {
        const cleanUrl = (req.url || "").split("?")[0];
        const match = cleanUrl.match(/^\/config\/([^/]+\.json)$/);
        if (!match || !CONFIG_FILES.includes(match[1])) {
          return next();
        }

        const filePath = path.join(sharedConfigDir, match[1]);
        if (!existsSync(filePath)) {
          return next();
        }

        res.setHeader("Content-Type", "application/json; charset=utf-8");
        res.setHeader("Cache-Control", "no-cache");
        res.end(readFileSync(filePath));
      });
    },
    closeBundle() {
      const targetDir = path.resolve(__dirname, "dist/config");
      mkdirSync(targetDir, { recursive: true });
      for (const fileName of CONFIG_FILES) {
        const src = path.join(sharedConfigDir, fileName);
        if (existsSync(src)) {
          copyFileSync(src, path.join(targetDir, fileName));
        }
      }
    },
  };
}

export default defineConfig({
  base: "./",
  plugins: [vue(), sharedConfigPlugin()],
  build: {
    outDir: "dist",
    emptyOutDir: true,
  },
});
