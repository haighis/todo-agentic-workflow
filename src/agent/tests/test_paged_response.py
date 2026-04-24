"""PagedResult envelope handling for list tools."""

from app.paged_response import items_from_paged_json


def test_items_from_paged_json_envelope() -> None:
    body = {
        "items": [{"id": "a"}],
        "page": 1,
        "pageSize": 20,
        "totalCount": 1,
        "nextCursor": None,
    }
    assert items_from_paged_json(body) == [{"id": "a"}]


def test_items_from_paged_json_bare_list() -> None:
    assert items_from_paged_json([{"x": 1}]) == [{"x": 1}]


def test_items_from_paged_json_empty() -> None:
    assert items_from_paged_json({}) == []
    assert items_from_paged_json(None) == []
