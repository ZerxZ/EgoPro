extends RefCounted
## 同一查询的编号顺序由宿主维护。只保留与当前可见区域相交的几批卡面。

var total := 0
var local_total := 0
var error := "workshop.no_result"
var _request: Callable
var _kind := ""
var _query := ""
var _batch_size := 1
var _batches: Dictionary[int,Array] = {}

func search(request: Callable, kind: String, query: String) -> void:
	_request = request
	_kind = kind
	_query = query.strip_edges()
	_batches.clear()
	var initial: Dictionary = _request.call("local_search",0,_kind,_query)
	_batches[0] = initial.get("cards",[])
	_batch_size = maxi(1,_batches[0].size())
	total = initial.get("total",0)
	local_total = initial.get("local_total",0)
	error = initial.get("error","workshop.no_result")

func invalidate() -> void:
	_batches.clear()

func at(index: int) -> Dictionary:
	if index<0 or index>=total: return {}
	var batch := floori(float(index)/_batch_size)
	if not _batches.has(batch):
		var result: Dictionary = _request.call("local_search",batch,_kind,_query)
		if result.get("page",-1)!=batch or result.get("total",-1)!=total: return {}
		_batches[batch] = result.cards
	var offset := index%_batch_size
	return _batches[batch][offset] if offset<_batches[batch].size() else {}

func keep(first: int, end: int) -> void:
	for batch: int in _batches.keys():
		if batch*_batch_size>=end or (batch+1)*_batch_size<=first:
			_batches.erase(batch)
