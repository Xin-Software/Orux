import { activitySource } from "./graph.mjs";

// These are projections of existing bindings/subscriptions, never a second graph document.
const cancellable = row => !["Workflow Input","Return","Parallel","Join","Merge","Wait for settlement"].includes(row.kind);
export function relationshipPorts(row, contract = {}, mode = "data") {
  if (mode === "cancellation") return {
    inputs:cancellable(row) ? [{id:"cancel",label:"Cancellation request"}] : [],
    outputs:["Cancel","Race"].includes(row.kind) ? [{id:row.id,label:"Cancel subscribers"}] : []
  };
  const outputs=[];
  function output(source,label,schema,depth=0) {
    outputs.push({id:source,label:label+" · "+(schema.type || "named"),schema});
    if(depth>=12 || Array.isArray(schema.type))return;
    for(const key of schema.required || []) if(schema.properties?.[key])
      output(source+"."+key,label+"."+key,schema.properties[key],depth+1);
  }
  for(const port of contract.declaredOutcomes || []) output(`ports.${row.id}.${port.id}`,port.label,port.schema);
  if(row.routes.some(route=>route.id==="failed") && contract.failure) output(`ports.${row.id}.failed`,"Failure",contract.failure);
  const inputs=[];
  if(contract.input) {
    inputs.push({id:"value",label:"Value · "+(contract.input.type || "named"),schema:contract.input});
    if(contract.input.type==="object") for(const [key,schema] of Object.entries(contract.input.properties || {}))
      inputs.push({id:"property:"+key,label:key+" · "+(schema.type || "named"),schema});
  }
  return {inputs,outputs};
}
export function sourceFor(row, input) {
  const binding=input==="value" ? row.value : row.value?.kind==="object" ? row.value.properties?.[input.slice(9)] : null;
  return binding?.kind==="reference" ? binding.source : null;
}
export function connectRelationship(row, input, source, mode) {
  if(mode==="cancellation") {
    row.cancellationSources=[...new Set([...(row.cancellationSources || []),source])];
    return;
  }
  if(input==="value") {
    if(row.value && sourceFor(row,input)!==source) throw Error("This input already has a value. Clear it in the inspector before connecting another source.");
    row.value={kind:"reference",source};
  } else {
    if(row.value && row.value.kind!=="object") throw Error("Select object construction in the inspector before connecting property inputs.");
    row.value ||= {kind:"object",properties:{}};
    const key=input.slice(9);
    if(row.value.properties[key] && sourceFor(row,input)!==source) throw Error("This property already has a value. Clear it in the inspector first.");
    row.value.properties[key]={kind:"reference",source};
  }
}
export function disconnectRelationship(row,input,source,mode) {
  if(mode==="cancellation") {
    row.cancellationSources=(row.cancellationSources || []).filter(id=>id!==source);
    if(!row.cancellationSources.length) delete row.cancellationSources;
  } else if(sourceFor(row,input)===source) {
    if(input==="value")delete row.value;
    else delete row.value.properties[input.slice(9)];
  }
}
export function relationshipCanvas(container, graph, contracts, mode, positions, select, connect, disconnect, move) {
  const df=new Drawflow(container);df.reroute=false;df.start();
  // Removing an activity is a graph operation, not a relationship edit. Keep it
  // available in the inspector while preventing Drawflow-only node deletion.
  df.removeNodeId=()=>{};
  container.classList.add("relationships",mode);
  const ids=new Map(), reverse=new Map(), ports=new Map();
  let painting=true;
  function text(parent,tag,value) {const element=document.createElement(tag);element.textContent=value;parent.append(element);}
  graph.document.rows.forEach((row,index)=>{
    const p=relationshipPorts(row,contracts[row.id],mode);ports.set(row.id,p);
    const card=document.createElement("div");text(card,"strong",row.title);text(card,"small",mode==="data"?"Typed data":"Cancellation");
    for(const port of p.inputs)text(card,"div","← "+port.label);
    for(const port of p.outputs)text(card,"div",port.label+" →");
    const at=positions[row.id] || [35+(index%3)*320,65+Math.floor(index/3)*250];
    const id=df.addNode("relationship",p.inputs.length,p.outputs.length,...at,"activity",{},card.outerHTML);
    ids.set(row.id,id);reverse.set(String(id),row.id);
    const node=container.querySelector("#node-"+id);node.dataset.row=row.id;node.onclick=()=>select(row.id);
    for(const [side,values] of [["input",p.inputs],["output",p.outputs]]) values.forEach((port,i)=>{
      const handle=node.querySelector(`.${side}_${i+1}`);handle.title=port.label;handle.dataset.port=port.id;handle.setAttribute("aria-label",port.label);
    });
  });
  for(const row of graph.document.rows) for(const [i,input] of ports.get(row.id).inputs.entries()) {
    const sources=mode==="cancellation" ? row.cancellationSources || [] : [sourceFor(row,input.id)].filter(Boolean);
    for(const source of sources)for(const producer of graph.document.rows) {
      const out=ports.get(producer.id).outputs.findIndex(port=>port.id===source);
      if(out>=0)df.addConnection(ids.get(producer.id),ids.get(row.id),"output_"+(out+1),"input_"+(i+1));
    }
  }
  painting=false;
  for(const [event,handler] of [["connectionCreated",connect],["connectionRemoved",disconnect]])df.on(event,edge=>{
    if(painting)return;
    const producer=reverse.get(String(edge.output_id)),target=reverse.get(String(edge.input_id));
    const output=ports.get(producer)?.outputs[Number(edge.output_class.slice(7))-1];
    const input=ports.get(target)?.inputs[Number(edge.input_class.slice(6))-1];
    if(output && input)handler(target,input,output.id);
  });
  df.on("nodeMoved",id=>{const node=df.getNodeFromId(id);move(reverse.get(String(id)),[node.pos_x,node.pos_y]);});
  return df;
}

// Project references without interpreting literal strings as workflow expressions.
function* references(binding) {
  if (!binding) return;
  if (binding.source) yield binding.source;
  if (binding.kind === "template" && typeof binding.value === "string")
    for (const match of binding.value.matchAll(/{{([\w-]+(?:\.[\w.-]+)?)}}/g)) yield match[1];
  for (const child of Object.values(binding.properties || {})) yield* references(child);
  for (const child of binding.items || []) yield* references(child);
  yield* references(binding.from);
  yield* references(binding.fallback);
}

function* dependencies(graph, target) {
  const question = graph.descriptors.get(target.kind)?.human ? {kind:"template", value:target.text} : null;
  const bindings = [
    target.value || question, target.right, target.recoveryInput,
    ...Object.values(target.inferenceSettings || {}),
    ...Object.values(target.toolArguments || {}).flatMap(args => Object.values(args)),
  ];
  for (const binding of bindings) for (const source of references(binding)) {
    const {row, outcome} = activitySource(source, graph.document.rows);
    const producer = source.split(".")[0] === "input" ? graph.row(graph.document.start) : row;
    if (!producer) continue;
    const index = producer.routes.findIndex(route =>
      outcome ? route.id === outcome : route.to === target.id);
    if (outcome && index < 0) continue;
    yield { producer, port: index < 0 ? 1 : index + 1 };
  }
}

// Data-only paths are annotations. Registering them as Drawflow connections
// would prevent dragging a real execution connection between the same ports.
export function showRelationships(df, graph, ids) {
  const layer = df.precanvas;
  const paths = [];
  for (const edge of layer.querySelectorAll(".connection")) edge.classList.add("execution-only");
  for (const target of graph.document.rows) {
    const seen = new Set();
    for (const {producer, port} of dependencies(graph, target)) {
      const from = ids.get(producer.id), to = ids.get(target.id);
      const output = "output_" + port;
      const key = from + "." + output;
      if (seen.has(key)) continue;
      seen.add(key);
      const edge = layer.querySelector(`.node_out_node-${from}.node_in_node-${to}.${output}`);
      if (edge) {
        edge.classList.replace("execution-only", "combined");
        continue;
      }
      const start = layer.querySelector(`#node-${from} .${output}`) || layer.querySelector("#node-" + from);
      const end = layer.querySelector(`#node-${to} .input_1`);
      const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
      const path = document.createElementNS(svg.namespaceURI, "path");
      svg.classList.add("data-only");
      svg.setAttribute("aria-label", producer.title + " → " + target.title);
      svg.append(path);
      layer.prepend(svg);
      paths.push({start, end, path});
    }
  }
  if (!paths.length) return;
  function position() {
    const origin = layer.getBoundingClientRect();
    for (const {start, end, path} of paths) {
      const a = start.getBoundingClientRect(), b = end.getBoundingClientRect();
      const x = (a.x + a.width/2 - origin.x)/df.zoom, y = (a.y + a.height/2 - origin.y)/df.zoom;
      const u = (b.x + b.width/2 - origin.x)/df.zoom, v = (b.y + b.height/2 - origin.y)/df.zoom;
      const bend = Math.abs(x-u) > 200 && Math.abs(y-v) < 100 ? 105 : 0;
      path.setAttribute("d", `M${x},${y} C${x+90},${y+bend} ${u-90},${v+bend} ${u},${v}`);
    }
  }
  position();
  df.on("mouseMove", () => { if (df.drag) position(); });
  df.on("nodeMoved", position);
}
