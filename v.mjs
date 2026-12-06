const r = await fetch("https://api.nuget.org/v3-flatcontainer/microsoft.data.sqlite/index.json");
const vs = (await r.json()).versions.filter(v => !v.includes("-"));
console.log("8.0.x 最新:", vs.filter(v => v.startsWith("8.0.")).slice(-3).join(", "));
