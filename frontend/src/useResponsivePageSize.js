import { useEffect, useState } from 'react'

function pageSizeForWidth(width) {
  if (width <= 760) return 5
  if (width <= 1100) return 8
  return 10
}

export default function useResponsivePageSize(setQuery) {
  const [pageSize, setPageSize] = useState(() => pageSizeForWidth(window.innerWidth))

  useEffect(() => {
    function updatePageSize() {
      const nextPageSize = pageSizeForWidth(window.innerWidth)
      setPageSize(current => current === nextPageSize ? current : nextPageSize)
    }

    window.addEventListener('resize', updatePageSize)
    return () => window.removeEventListener('resize', updatePageSize)
  }, [])

  useEffect(() => {
    // Keep the page from a request's return link on first load. A resize starts a new page.
    setQuery(current => current.pageSize === pageSize
      ? current
      : { ...current, pageSize, page: current.pageSize ? 1 : current.page })
  }, [pageSize, setQuery])

  return pageSize
}
